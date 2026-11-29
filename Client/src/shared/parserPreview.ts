export interface ParsedPreview {
  title: string;
  priority: 1 | 2 | 3 | 4;
  projectName: string | null;
  labels: string[];
  dueDate: string | null;
  dueTime: string | null;
  recurrenceSummary: string | null;
  recurrenceFrequency: 'Daily' | 'Weekly' | 'Monthly' | 'Yearly' | null;
  recurrenceInterval: number | null;
}

const WEEKDAYS: Record<string, number> = {
  sun: 0, sunday: 0,
  mon: 1, monday: 1,
  tue: 2, tues: 2, tuesday: 2,
  wed: 3, wednesday: 3,
  thu: 4, thur: 4, thurs: 4, thursday: 4,
  fri: 5, friday: 5,
  sat: 6, saturday: 6,
};

const MONTHS: Record<string, number> = {
  jan: 1, january: 1, feb: 2, february: 2, mar: 3, march: 3,
  apr: 4, april: 4, may: 5, jun: 6, june: 6, jul: 7, july: 7,
  aug: 8, august: 8, sep: 9, sept: 9, september: 9, oct: 10, october: 10,
  nov: 11, november: 11, dec: 12, december: 12,
};

function getLocalParts(now: Date, timeZone: string) {
  const fmt = new Intl.DateTimeFormat('en-CA', {
    timeZone,
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
    hour: '2-digit',
    minute: '2-digit',
    hour12: false,
  });
  const parts = Object.fromEntries(fmt.formatToParts(now).map((p) => [p.type, p.value]));
  const year = Number(parts.year);
  const month = Number(parts.month);
  const day = Number(parts.day);
  const hour = Number(parts.hour) % 24;
  const minute = Number(parts.minute);
  return { year, month, day, hour, minute };
}

function formatDate(year: number, month: number, day: number): string {
  return `${year}-${String(month).padStart(2, '0')}-${String(day).padStart(2, '0')}`;
}

function addDaysToYmd(ymd: string, days: number): string {
  const [y, m, d] = ymd.split('-').map(Number);
  const dt = new Date(Date.UTC(y, m - 1, d + days));
  return formatDate(dt.getUTCFullYear(), dt.getUTCMonth() + 1, dt.getUTCDate());
}

function daysInMonth(year: number, month: number): number {
  return new Date(Date.UTC(year, month, 0)).getUTCDate();
}

function dayOfWeekFromYmd(ymd: string): number {
  const [y, m, d] = ymd.split('-').map(Number);
  return new Date(Date.UTC(y, m - 1, d)).getUTCDay();
}

function removeSpan(text: string, index: number, length: number): string {
  return `${text.slice(0, index)} ${text.slice(index + length)}`;
}

/**
 * Deterministic client-side preview parser mirroring Server's TaskInputParser strategies.
 * Provides zero-latency visual feedback as the user types in Quick Add.
 */
export function parseTaskPreview(
  rawInput: string,
  timeZone: string = Intl.DateTimeFormat().resolvedOptions().timeZone || 'UTC',
  now: Date = new Date()
): ParsedPreview {
  let working = rawInput ?? '';
  const local = getLocalParts(now, timeZone);
  const localToday = formatDate(local.year, local.month, local.day);
  const localMinutes = local.hour * 60 + local.minute;

  let priority: 1 | 2 | 3 | 4 = 4;
  let projectName: string | null = null;
  const labels: string[] = [];
  let dueDate: string | null = null;
  let dueTime: string | null = null;
  let recurrenceSummary: string | null = null;
  let recurrenceFrequency: ParsedPreview['recurrenceFrequency'] = null;
  let recurrenceInterval: number | null = null;
  let recurrenceDays: number[] = [];
  let recurrenceAnchorDay: number | null = null;
  let isLastDayOfMonth = false;

  // 1. Priority
  const priorityMatches = [...working.matchAll(/(?<!\S)p([1-4])(?!\S)/gi)];
  if (priorityMatches.length > 0) {
    priority = Number(priorityMatches[priorityMatches.length - 1][1]) as 1 | 2 | 3 | 4;
    for (let i = priorityMatches.length - 1; i >= 0; i--) {
      const m = priorityMatches[i];
      working = removeSpan(working, m.index!, m[0].length);
    }
  }

  // 2. Project
  const projectMatches = [...working.matchAll(/(?<!\S)#([A-Za-z0-9][A-Za-z0-9_-]{0,49})(?!\S)/g)];
  if (projectMatches.length > 0) {
    projectName = projectMatches[projectMatches.length - 1][1];
    for (let i = projectMatches.length - 1; i >= 0; i--) {
      const m = projectMatches[i];
      working = removeSpan(working, m.index!, m[0].length);
    }
  }

  // 3. Labels
  const labelMatches = [...working.matchAll(/(?<!\S)@([A-Za-z0-9][A-Za-z0-9_-]{0,49})(?!\S)/g)];
  const seenLabels = new Set<string>();
  for (const m of labelMatches) {
    const key = m[1].toLowerCase();
    if (!seenLabels.has(key)) {
      seenLabels.add(key);
      labels.push(m[1]);
    }
  }
  for (let i = labelMatches.length - 1; i >= 0; i--) {
    const m = labelMatches[i];
    working = removeSpan(working, m.index!, m[0].length);
  }

  // 4. Recurrence
  const dayAlt = '(?:mon|monday|tue|tues|tuesday|wed|wednesday|thu|thur|thurs|thursday|fri|friday|sat|saturday|sun|sunday)';
  const dayListPattern = `(${dayAlt}\\b(?:\\s*(?:,|\\band\\b)\\s*${dayAlt}\\b|\\s+${dayAlt}\\b)*)`;

  const recurrencePatterns: Array<{
    regex: RegExp;
    handle: (m: RegExpMatchArray) => void;
  }> = [
    {
      regex: /\bevery\s+last\s+day\s+of\s+(?:the\s+)?month\b/i,
      handle: () => {
        recurrenceFrequency = 'Monthly';
        recurrenceInterval = 1;
        isLastDayOfMonth = true;
        recurrenceSummary = 'Every last day of month';
      },
    },
    {
      regex: /\bevery\s+(?:(\d+)\s+)?months?(?:\s+on\s+(?:the\s+)?(\d{1,2})(?:st|nd|rd|th)?)?\b|\bmonthly\b/i,
      handle: (m) => {
        recurrenceFrequency = 'Monthly';
        recurrenceInterval = m[1] ? Math.max(1, Number(m[1])) : 1;
        recurrenceAnchorDay = m[2] ? Math.min(31, Math.max(1, Number(m[2]))) : null;
        recurrenceSummary = m[0].trim();
      },
    },
    {
      regex: new RegExp(`\\bevery\\s+(?:(\\d+)\\s+)?weeks?\\s+(?:on\\s+)?${dayListPattern}`, 'i'),
      handle: (m) => {
        recurrenceFrequency = 'Weekly';
        recurrenceInterval = m[1] ? Math.max(1, Number(m[1])) : 1;
        recurrenceDays = m[2]
          .split(/[\s,]+|\band\b/i)
          .map((t) => WEEKDAYS[t.trim().toLowerCase()])
          .filter((d) => d !== undefined);
        recurrenceSummary = m[0].trim();
      },
    },
    {
      regex: /\bevery\s+weekdays?\b|\bweekdays\b/i,
      handle: () => {
        recurrenceFrequency = 'Weekly';
        recurrenceInterval = 1;
        recurrenceDays = [1, 2, 3, 4, 5];
        recurrenceSummary = 'Every weekday';
      },
    },
    {
      regex: new RegExp(`\\bevery\\s+${dayListPattern}`, 'i'),
      handle: (m) => {
        recurrenceFrequency = 'Weekly';
        recurrenceInterval = 1;
        recurrenceDays = m[1]
          .split(/[\s,]+|\band\b/i)
          .map((t) => WEEKDAYS[t.trim().toLowerCase()])
          .filter((d) => d !== undefined);
        recurrenceSummary = m[0].trim();
      },
    },
    {
      regex: /\bevery\s+(?:(\d+)\s+)?weeks?\b|\bweekly\b/i,
      handle: (m) => {
        recurrenceFrequency = 'Weekly';
        recurrenceInterval = m[1] ? Math.max(1, Number(m[1])) : 1;
        recurrenceSummary = m[0].trim();
      },
    },
    {
      regex: /\bevery\s+(?:(\d+)\s+)?years?\b|\byearly\b|\bannually\b/i,
      handle: (m) => {
        recurrenceFrequency = 'Yearly';
        recurrenceInterval = m[1] ? Math.max(1, Number(m[1])) : 1;
        recurrenceSummary = m[0].trim();
      },
    },
    {
      regex: /\bevery\s+(?:(\d+)\s+)?days?\b|\bdaily\b/i,
      handle: (m) => {
        recurrenceFrequency = 'Daily';
        recurrenceInterval = m[1] ? Math.max(1, Number(m[1])) : 1;
        recurrenceSummary = m[0].trim();
      },
    },
  ];

  for (const p of recurrencePatterns) {
    const match = working.match(p.regex);
    if (match && match.index !== undefined) {
      p.handle(match);
      working = removeSpan(working, match.index, match[0].length);
      break;
    }
  }

  // 5. Date
  const isoMatch = working.match(/\b(\d{4}-\d{2}-\d{2})\b/);
  if (isoMatch && isoMatch.index !== undefined) {
    dueDate = isoMatch[1];
    working = removeSpan(working, isoMatch.index, isoMatch[0].length);
  } else {
    const todMatch = working.match(/\b(?:today|tod)\b/i);
    const tomMatch = working.match(/\b(?:tomorrow|tom|tmr)\b/i);
    const relMatch = working.match(/\bin\s+(\d+)\s+(days?|weeks?|months?)\b/i);
    const monDayMatch = working.match(/\b(jan|january|feb|february|mar|march|apr|april|may|jun|june|jul|july|aug|august|sep|sept|september|oct|october|nov|november|dec|december)\s+(\d{1,2})(?:st|nd|rd|th)?\b/i);
    const wdMatch = working.match(/\b(?:next\s+)?(mon|monday|tue|tues|tuesday|wed|wednesday|thu|thur|thurs|thursday|fri|friday|sat|saturday|sun|sunday)\b/i);

    if (todMatch && todMatch.index !== undefined) {
      dueDate = localToday;
      working = removeSpan(working, todMatch.index, todMatch[0].length);
    } else if (tomMatch && tomMatch.index !== undefined) {
      dueDate = addDaysToYmd(localToday, 1);
      working = removeSpan(working, tomMatch.index, tomMatch[0].length);
    } else if (relMatch && relMatch.index !== undefined) {
      const cnt = Number(relMatch[1]);
      const unit = relMatch[2].toLowerCase();
      if (unit.startsWith('day')) dueDate = addDaysToYmd(localToday, cnt);
      else if (unit.startsWith('week')) dueDate = addDaysToYmd(localToday, cnt * 7);
      else {
        const dt = new Date(Date.UTC(local.year, local.month - 1 + cnt, local.day));
        dueDate = formatDate(dt.getUTCFullYear(), dt.getUTCMonth() + 1, dt.getUTCDate());
      }
      working = removeSpan(working, relMatch.index, relMatch[0].length);
    } else if (monDayMatch && monDayMatch.index !== undefined) {
      const m = MONTHS[monDayMatch[1].toLowerCase()];
      const d = Number(monDayMatch[2]);
      let y = local.year;
      let candidate = formatDate(y, m, Math.min(d, daysInMonth(y, m)));
      if (candidate < localToday) {
        y++;
        candidate = formatDate(y, m, Math.min(d, daysInMonth(y, m)));
      }
      dueDate = candidate;
      working = removeSpan(working, monDayMatch.index, monDayMatch[0].length);
    } else if (wdMatch && wdMatch.index !== undefined) {
      const target = WEEKDAYS[wdMatch[1].toLowerCase()];
      let ahead = (target - dayOfWeekFromYmd(localToday) + 7) % 7;
      if (ahead === 0) ahead = 7;
      dueDate = addDaysToYmd(localToday, ahead);
      working = removeSpan(working, wdMatch.index, wdMatch[0].length);
    }
  }

  // 6. Time
  let dueMinutes: number | null = null;
  const m12 = working.match(/\b(?:at\s+)?(\d{1,2})(?::([0-5]\d))?\s*(am|pm)\b/i);
  if (m12 && m12.index !== undefined) {
    const h12 = Number(m12[1]);
    if (h12 >= 1 && h12 <= 12) {
      const min = m12[2] ? Number(m12[2]) : 0;
      const h24 = (h12 % 12) + (m12[3].toLowerCase() === 'pm' ? 12 : 0);
      dueTime = `${String(h24).padStart(2, '0')}:${String(min).padStart(2, '0')}`;
      dueMinutes = h24 * 60 + min;
      working = removeSpan(working, m12.index, m12[0].length);
    }
  } else {
    const m24 = working.match(/\b(?:at\s+)?([01]?\d|2[0-3]):([0-5]\d)\b/i);
    if (m24 && m24.index !== undefined) {
      const h24 = Number(m24[1]);
      const min = Number(m24[2]);
      dueTime = `${String(h24).padStart(2, '0')}:${String(min).padStart(2, '0')}`;
      dueMinutes = h24 * 60 + min;
      working = removeSpan(working, m24.index, m24[0].length);
    }
  }

  if (dueTime && !dueDate && !recurrenceFrequency) {
    dueDate = dueMinutes! > localMinutes ? localToday : addDaysToYmd(localToday, 1);
  }

  if (recurrenceFrequency && !dueDate) {
    if (recurrenceFrequency === 'Weekly' && recurrenceDays.length > 0) {
      for (let offset = 0; offset < 7; offset++) {
        const cand = addDaysToYmd(localToday, offset);
        if (recurrenceDays.includes(dayOfWeekFromYmd(cand))) {
          if (offset === 0 && dueMinutes !== null && dueMinutes <= localMinutes) continue;
          dueDate = cand;
          break;
        }
      }
    } else if (recurrenceFrequency === 'Monthly' && isLastDayOfMonth) {
      dueDate = formatDate(local.year, local.month, daysInMonth(local.year, local.month));
    } else if (recurrenceFrequency === 'Monthly' && recurrenceAnchorDay !== null) {
      const cand = formatDate(local.year, local.month, Math.min(recurrenceAnchorDay, daysInMonth(local.year, local.month)));
      if (cand >= localToday) {
        dueDate = cand;
      } else {
        const nextM = local.month === 12 ? 1 : local.month + 1;
        const nextY = local.month === 12 ? local.year + 1 : local.year;
        dueDate = formatDate(nextY, nextM, Math.min(recurrenceAnchorDay, daysInMonth(nextY, nextM)));
      }
    } else {
      dueDate = dueMinutes !== null && dueMinutes <= localMinutes ? addDaysToYmd(localToday, 1) : localToday;
    }
  }

  const title = working.trim().replace(/\s{2,}/g, ' ') || rawInput.trim();

  return {
    title,
    priority,
    projectName,
    labels,
    dueDate,
    dueTime,
    recurrenceSummary,
    recurrenceFrequency,
    recurrenceInterval,
  };
}
