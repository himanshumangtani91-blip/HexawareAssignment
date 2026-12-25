/**
 * Workflow & RBAC enums matching the backend database INTEGER codes
 * (see database/schema.sql & backend/CountryDocumentSubmission.Api/Enums/WorkflowEnums.cs).
 *
 * The REST API serializes enum values as readable strings via JsonStringEnumConverter.
 */

export enum CountryRoleCode {
  CountryEditor = 1,
  CountryReviewer = 2,
}

export enum SubmissionStatusCode {
  Draft = 1,
  InReview = 2,
  ReturnedForRevision = 3,
  Approved = 4,
  Completed = 5,
}

export enum WorkflowStepTypeCode {
  CountryDecision = 1,
  CountryDistribution = 2,
}

export enum DecisionOutcomeCode {
  Draft = 0,
  Pending = 1,
  Approved = 2,
  Returned = 3,
}

export enum AuditEventTypeCode {
  SubmissionCreated = 1,
  DocumentUploaded = 2,
  DecisionSubmitted = 3,
  DecisionResubmitted = 4,
  DecisionApproved = 5,
  DecisionReturned = 6,
  DistributionCompleted = 7,
}

export enum CountryRole {
  CountryEditor = 'CountryEditor',
  CountryReviewer = 'CountryReviewer',
}

export enum SubmissionStatus {
  Draft = 'Draft',
  InReview = 'InReview',
  ReturnedForRevision = 'ReturnedForRevision',
  Approved = 'Approved',
  Completed = 'Completed',
}

export enum WorkflowStepType {
  CountryDecision = 'CountryDecision',
  CountryDistribution = 'CountryDistribution',
}

export enum DecisionOutcome {
  Draft = 'Draft',
  Pending = 'Pending',
  Approved = 'Approved',
  Returned = 'Returned',
}

export enum AuditEventType {
  SubmissionCreated = 'SubmissionCreated',
  DocumentUploaded = 'DocumentUploaded',
  DecisionSubmitted = 'DecisionSubmitted',
  DecisionResubmitted = 'DecisionResubmitted',
  DecisionApproved = 'DecisionApproved',
  DecisionReturned = 'DecisionReturned',
  DistributionCompleted = 'DistributionCompleted',
}
