import { describe, expect, it } from 'vitest';
import fixtures from '../../shared/parser-fixtures.json';
import { parseTaskPreview } from '../src/shared/parserPreview';

describe('parseTaskPreview (shared fixtures parity)', () => {
  const fixedNow = new Date(fixtures.fixedNowUtc);

  for (const tc of fixtures.cases) {
    it(tc.name, () => {
      const result = parseTaskPreview(tc.input, fixtures.timeZone, fixedNow);
      expect(result.title).toBe(tc.expectedTitle);
      expect(result.priority).toBe(tc.expectedPriority);
      expect(result.projectName).toBe(tc.expectedProject);
      expect(result.labels).toEqual(tc.expectedLabels);
      expect(result.dueDate).toBe(tc.expectedDueDate);
      expect(result.dueTime).toBe(tc.expectedDueTime);

      if ('expectedRecurrenceFrequency' in tc && tc.expectedRecurrenceFrequency) {
        expect(result.recurrenceFrequency).toBe(tc.expectedRecurrenceFrequency);
      }
      if ('expectedRecurrenceInterval' in tc && tc.expectedRecurrenceInterval) {
        expect(result.recurrenceInterval).toBe(tc.expectedRecurrenceInterval);
      }
    });
  }
});
