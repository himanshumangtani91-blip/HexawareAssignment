import {
  AuditEventType,
  CountryRole,
  DecisionOutcome,
  SubmissionStatus,
  WorkflowStepType,
} from './workflow.enums';

export {
  AuditEventType,
  AuditEventTypeCode,
  CountryRole,
  CountryRoleCode,
  DecisionOutcome,
  DecisionOutcomeCode,
  SubmissionStatus,
  SubmissionStatusCode,
  WorkflowStepType,
  WorkflowStepTypeCode,
} from './workflow.enums';

export interface CountryDto {
  code: string;
  name: string;
}

export interface UserRoleDto {
  countryCode: string;
  role: CountryRole;
}

export interface UserProfileDto {
  id: string;
  displayName: string;
  email: string;
  roles: UserRoleDto[];
}

export interface ReviewerDto {
  id: string;
  displayName: string;
  email: string;
  countryCode: string;
}

export interface RecipientDto {
  id: string;
  countryCode: string;
  name: string;
  department: string;
}

export interface WorkingDocumentDto {
  fileName: string;
  contentType: string;
  sizeBytes: number;
  sha256Hash: string;
  uploadedByUserId: string;
  uploadedAtUtc: string;
}

export interface DocumentSnapshotDto {
  id: number;
  versionNumber: number;
  fileName: string;
  contentType: string;
  sizeBytes: number;
  sha256Hash: string;
  submittedByUserId: string;
  submittedByDisplayName: string;
  submittedAtUtc: string;
  submissionNotes: string | null;
  assignedReviewerId: string;
  assignedReviewerDisplayName: string;
  outcome: DecisionOutcome;
  reviewedByUserId: string | null;
  reviewedByDisplayName: string | null;
  reviewedAtUtc: string | null;
  reviewComments: string | null;
}

export interface WorkflowStepDto {
  id: number;
  stepOrder: number;
  stepType: WorkflowStepType;
  status: string;
  assignedReviewerId: string | null;
  assignedReviewerDisplayName: string | null;
  currentSnapshotId: number | null;
  currentSnapshotVersion: number | null;
  approvedSnapshotId: number | null;
  approvedSnapshotVersion: number | null;
  recipientId: string | null;
  recipientName: string | null;
  completedByUserId: string | null;
  completedByDisplayName: string | null;
  completedAtUtc: string | null;
  notes: string | null;
}

export interface SubmissionSummaryDto {
  id: number;
  countryCode: string;
  countryName: string;
  title: string;
  status: SubmissionStatus;
  createdByUserId: string;
  createdByDisplayName: string;
  createdAtUtc: string;
  updatedAtUtc: string;
  snapshotCount: number;
  approvedSnapshotVersion: number | null;
}

export interface SubmissionDetailDto {
  id: number;
  countryCode: string;
  countryName: string;
  title: string;
  description: string | null;
  status: SubmissionStatus;
  createdByUserId: string;
  createdByDisplayName: string;
  createdAtUtc: string;
  updatedAtUtc: string;
  workingDocument: WorkingDocumentDto | null;
  steps: WorkflowStepDto[];
  snapshots: DocumentSnapshotDto[];
}

export interface AuditEntryDto {
  id: number;
  submissionId: number;
  eventType: AuditEventType;
  actorUserId: string;
  actorDisplayName: string;
  actorRole: CountryRole;
  stepType: WorkflowStepType | null;
  snapshotVersion: number | null;
  targetUserId: string | null;
  recipientId: string | null;
  details: string | null;
  occurredAtUtc: string;
}

export interface CreateSubmissionRequest {
  countryCode: string;
  title: string;
  description?: string | null;
}

export interface SubmitDecisionRequest {
  reviewerId: string;
  notes?: string | null;
}

export interface ApproveDecisionRequest {
  comments?: string | null;
}

export interface ReturnDecisionRequest {
  comments: string;
}

export interface CompleteDistributionRequest {
  recipientId: string;
  notes?: string | null;
}

export interface ProblemDetails {
  title?: string;
  status?: number;
  detail?: string;
  errors?: Record<string, string[]>;
}
