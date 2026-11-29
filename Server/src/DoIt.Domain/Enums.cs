namespace DoIt.Domain;

public enum Priority : short
{
    P1 = 1,
    P2 = 2,
    P3 = 3,
    P4 = 4
}

public enum TaskItemStatus : short
{
    Active = 0,
    Completed = 1
}

public enum RecurrenceFrequency
{
    Daily = 1,
    Weekly = 2,
    Monthly = 3,
    Yearly = 4
}

public enum RecurrenceMode
{
    FixedSchedule = 1,
    FromCompletion = 2
}
