using System.Text.Json;
using DoIt.Domain;
using DoIt.Domain.Parsing;
using FluentAssertions;
using Microsoft.Extensions.Time.Testing;

namespace DoIt.UnitTests;

public sealed class TaskInputParserTests
{
    public sealed record FixtureSuite(string FixedNowUtc, string TimeZone, List<FixtureCase> Cases);
    public sealed record FixtureCase(
        string Name,
        string Input,
        string ExpectedTitle,
        int ExpectedPriority,
        string? ExpectedProject,
        List<string> ExpectedLabels,
        string? ExpectedDueDate,
        string? ExpectedDueTime,
        string? ExpectedRecurrenceFrequency,
        int? ExpectedRecurrenceInterval);

    public static IEnumerable<object[]> SharedFixtures()
    {
        var json = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "parser-fixtures.json"));
        var suite = JsonSerializer.Deserialize<FixtureSuite>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        })!;

        foreach (var item in suite.Cases)
        {
            yield return [suite.FixedNowUtc, suite.TimeZone, item];
        }
    }

    [Theory]
    [MemberData(nameof(SharedFixtures))]
    public void Parse_MatchesSharedFixtures(string fixedNowUtc, string timeZone, FixtureCase testCase)
    {
        var clock = new FakeTimeProvider(DateTimeOffset.Parse(fixedNowUtc));
        var parser = TaskInputParser.CreateDefault(clock);

        var draft = parser.Parse(testCase.Input, timeZone);

        draft.Title.Should().Be(testCase.ExpectedTitle, testCase.Name);
        ((int)draft.Priority).Should().Be(testCase.ExpectedPriority, testCase.Name);
        draft.ProjectName.Should().Be(testCase.ExpectedProject, testCase.Name);
        draft.Labels.Should().BeEquivalentTo(testCase.ExpectedLabels, testCase.Name);

        if (testCase.ExpectedDueDate is null)
            draft.DueDate.Should().BeNull(testCase.Name);
        else
            draft.DueDate.Should().Be(DateOnly.Parse(testCase.ExpectedDueDate), testCase.Name);

        if (testCase.ExpectedDueTime is null)
            draft.DueTime.Should().BeNull(testCase.Name);
        else
            draft.DueTime.Should().Be(TimeOnly.Parse(testCase.ExpectedDueTime), testCase.Name);

        if (testCase.ExpectedRecurrenceFrequency is not null)
        {
            draft.RecurrenceRule.Should().NotBeNull(testCase.Name);
            draft.RecurrenceRule!.Frequency.ToString().Should().Be(testCase.ExpectedRecurrenceFrequency);
            if (testCase.ExpectedRecurrenceInterval.HasValue)
                draft.RecurrenceRule.Interval.Should().Be(testCase.ExpectedRecurrenceInterval.Value);
        }
    }

    [Fact]
    public void Parse_FallsBackToRawInput_WhenOnlyTokensGiven()
    {
        var clock = new FakeTimeProvider(DateTimeOffset.Parse("2026-11-29T09:00:00Z"));
        var parser = TaskInputParser.CreateDefault(clock);

        var draft = parser.Parse("#Work @urgent p1", "UTC");

        draft.Title.Should().Be("#Work @urgent p1");
        draft.Priority.Should().Be(Priority.P1);
        draft.ProjectName.Should().Be("Work");
        draft.Labels.Should().ContainSingle("urgent");
    }

    [Fact]
    public void Parse_MonthDayPastInCurrentYear_RollsToNextYear()
    {
        var clock = new FakeTimeProvider(DateTimeOffset.Parse("2026-11-29T09:00:00Z"));
        var parser = TaskInputParser.CreateDefault(clock);

        var draft = parser.Parse("Renew passport Mar 15", "UTC");

        draft.Title.Should().Be("Renew passport");
        draft.DueDate.Should().Be(new DateOnly(2027, 3, 15));
    }
}
