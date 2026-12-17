export type Role = 'Admin' | 'HR' | 'Manager' | 'Employee';
export type AttendanceStatus = 'Present' | 'Late' | 'HalfDay' | 'Absent';
export type CorrectionStatus = 'Pending' | 'Approved' | 'Rejected';
export type LeaveStatus = 'Pending' | 'Approved' | 'Rejected' | 'Cancelled';
export type PayrollRunStatus = 'Draft' | 'Finalized';

export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
}

export interface UserInfo {
  userId: string;
  email: string;
  role: Role;
  isActive: boolean;
  employeeId?: string | null;
  employeeCode?: string | null;
  fullName?: string | null;
}

export interface AuthResponse {
  accessToken: string;
  accessTokenExpiresAtUtc: string;
  refreshToken: string;
  refreshTokenExpiresAtUtc: string;
  user: UserInfo;
}

export interface Department {
  id: string;
  name: string;
  code: string;
  description?: string | null;
  isActive: boolean;
}

export interface Shift {
  id: string;
  name: string;
  startTime: string;
  endTime: string;
  graceMinutes: number;
  workingDays: string;
  isActive: boolean;
}

export interface OfficeLocation {
  id: string;
  name: string;
  latitude: number;
  longitude: number;
  radiusMeters: number;
  isActive: boolean;
}

export interface Holiday {
  id: string;
  name: string;
  date: string;
  description?: string | null;
}

export interface Employee {
  id: string;
  employeeCode: string;
  firstName: string;
  lastName: string;
  fullName: string;
  email: string;
  phone?: string | null;
  designation: string;
  departmentId: string;
  departmentName: string;
  managerId?: string | null;
  managerName?: string | null;
  shiftId: string;
  shiftName: string;
  officeLocationId?: string | null;
  officeLocationName?: string | null;
  joinDate: string;
  baseSalary?: number | null;
  allowances?: number | null;
  isActive: boolean;
  role?: Role | null;
}

export interface AttendanceRecord {
  id: string;
  employeeId: string;
  employeeCode: string;
  employeeName: string;
  date: string;
  checkInUtc?: string | null;
  checkOutUtc?: string | null;
  status: AttendanceStatus;
  isLate: boolean;
  lateMinutes: number;
  earlyLeaveMinutes: number;
  overtimeMinutes: number;
  workedMinutes: number;
  isMissingCheckout: boolean;
  isManualEntry: boolean;
  notes?: string | null;
}

export interface AttendanceCorrection {
  id: string;
  attendanceRecordId: string;
  employeeId: string;
  employeeName: string;
  attendanceDate: string;
  requestedCheckInUtc?: string | null;
  requestedCheckOutUtc?: string | null;
  reason: string;
  status: CorrectionStatus;
  reviewedByEmployeeId?: string | null;
  reviewedByName?: string | null;
  reviewedAtUtc?: string | null;
  reviewNotes?: string | null;
  createdAtUtc: string;
}

export interface LeaveType {
  id: string;
  name: string;
  code: string;
  annualEntitlementDays: number;
  isPaid: boolean;
  carryForwardLimit: number;
  isActive: boolean;
}

export interface LeaveBalance {
  id: string;
  employeeId: string;
  leaveTypeId: string;
  leaveTypeName: string;
  leaveTypeCode: string;
  isPaid: boolean;
  year: number;
  entitledDays: number;
  carriedForwardDays: number;
  usedDays: number;
  remainingDays: number;
}

export interface LeaveRequest {
  id: string;
  employeeId: string;
  employeeCode: string;
  employeeName: string;
  leaveTypeId: string;
  leaveTypeName: string;
  startDate: string;
  endDate: string;
  isHalfDay: boolean;
  totalDays: number;
  reason: string;
  status: LeaveStatus;
  reviewedByEmployeeId?: string | null;
  reviewedByName?: string | null;
  reviewedAtUtc?: string | null;
  reviewNotes?: string | null;
  createdAtUtc: string;
}

export interface TeamLeaveCalendarItem {
  leaveRequestId: string;
  employeeId: string;
  employeeName: string;
  leaveTypeName: string;
  startDate: string;
  endDate: string;
  isHalfDay: boolean;
  totalDays: number;
}

export interface PayrollRun {
  id: string;
  year: number;
  month: number;
  status: PayrollRunStatus;
  generatedAtUtc: string;
  finalizedAtUtc?: string | null;
  payslipCount: number;
  totalNetPay: number;
}

export interface Payslip {
  id: string;
  payrollRunId: string;
  employeeId: string;
  employeeCode: string;
  employeeName: string;
  departmentName: string;
  designation: string;
  year: number;
  month: number;
  runStatus: PayrollRunStatus;
  totalWorkingDays: number;
  workedDays: number;
  absentDays: number;
  unpaidLeaveDays: number;
  lateArrivals: number;
  latePenaltyDays: number;
  overtimeHours: number;
  baseSalary: number;
  allowances: number;
  proRatedBase: number;
  proRatedAllowances: number;
  overtimePay: number;
  grossPay: number;
  absentDeduction: number;
  unpaidLeaveDeduction: number;
  lateDeduction: number;
  totalDeductions: number;
  netPay: number;
}

export interface NotificationItem {
  id: string;
  title: string;
  message: string;
  type: string;
  isRead: boolean;
  readAtUtc?: string | null;
  referenceId?: string | null;
  createdAtUtc: string;
}

export interface AuditLogItem {
  id: string;
  userAccountId?: string | null;
  userEmail?: string | null;
  entityName: string;
  entityId: string;
  action: string;
  oldValuesJson?: string | null;
  newValuesJson?: string | null;
  timestampUtc: string;
}

export interface DashboardReport {
  date: string;
  headcount: number;
  checkedInToday: number;
  lateToday: number;
  onLeaveToday: number;
  notYetCheckedInToday: number;
  pendingLeaveApprovals: number;
  pendingCorrectionApprovals: number;
  sevenDayTrend: Array<{
    date: string;
    present: number;
    late: number;
    absent: number;
    onLeave: number;
  }>;
  departmentBreakdown: Array<{
    departmentId: string;
    departmentName: string;
    headcount: number;
    checkedInToday: number;
    lateToday: number;
    onLeaveToday: number;
  }>;
}

export interface MonthlyAttendanceSummary {
  employeeId: string;
  employeeCode: string;
  employeeName: string;
  departmentName: string;
  totalWorkingDays: number;
  workedDays: number;
  absentDays: number;
  paidLeaveDays: number;
  unpaidLeaveDays: number;
  lateArrivals: number;
  totalOvertimeMinutes: number;
}
