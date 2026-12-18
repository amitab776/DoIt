export type Priority = 'P1' | 'P2' | 'P3' | 'P4';
export type TaskItemStatus = 'Active' | 'Completed';
export type RecurrenceFrequency = 'Daily' | 'Weekly' | 'Monthly' | 'Yearly';

export interface RecurrenceRule {
  frequency: RecurrenceFrequency;
  interval: number;
  daysOfWeek: string[];
  anchorDay?: number | null;
  isLastDayOfMonth: boolean;
  anchorMonth?: number | null;
  mode: 'FixedSchedule' | 'FromCompletion';
}

export interface UserDto {
  id: string;
  email: string;
  displayName: string;
  defaultTimeZone: string;
}

export interface AuthResponse {
  accessToken: string;
  expiresInSeconds: number;
  user: UserDto;
}

export interface ProjectSummaryDto {
  id: string;
  name: string;
  colorHex: string;
  isInbox: boolean;
}

export interface LabelSummaryDto {
  id: string;
  name: string;
  colorHex: string;
}

export interface TaskDto {
  id: string;
  projectId: string;
  project: ProjectSummaryDto;
  title: string;
  note?: string | null;
  priority: Priority;
  dueDate?: string | null;
  dueTime?: string | null;
  hasTime: boolean;
  timeZoneId: string;
  dueAtUtc?: string | null;
  recurrenceRule?: RecurrenceRule | null;
  status: TaskItemStatus;
  completedAtUtc?: string | null;
  createdAtUtc: string;
  updatedAtUtc: string;
  labels: LabelSummaryDto[];
}

export interface TodayViewResponse {
  localToday: string;
  overdue: TaskDto[];
  today: TaskDto[];
  completedTodayCount: number;
}

export interface BulkRescheduleResponse {
  tasks: TaskDto[];
  undoActionId: string;
  undoExpiresAtUtc: string;
}

export interface UpcomingDayGroup {
  date: string;
  tasks: TaskDto[];
}

export interface UpcomingViewResponse {
  startDate: string;
  days: UpcomingDayGroup[];
}

export interface ProjectDto {
  id: string;
  name: string;
  colorHex: string;
  isInbox: boolean;
  sortOrder: number;
  activeTaskCount: number;
}

export interface LabelDto {
  id: string;
  name: string;
  colorHex: string;
  activeTaskCount: number;
}

export interface TaskMutationResponse {
  task: TaskDto;
  undoActionId?: string | null;
  undoExpiresAtUtc?: string | null;
}

export interface DeleteTaskResponse {
  deletedTaskId: string;
  undoActionId: string;
  undoExpiresAtUtc: string;
}
