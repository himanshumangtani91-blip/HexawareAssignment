import { CommonModule, DatePipe } from '@angular/common';
import { HttpErrorResponse, HttpResponse } from '@angular/common/http';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import {
  AuditEntryDto,
  CountryDto,
  CountryRole,
  DocumentSnapshotDto,
  ProblemDetails,
  RecipientDto,
  ReviewerDto,
  SubmissionDetailDto,
  SubmissionStatus,
  SubmissionSummaryDto,
  UserProfileDto,
  WorkflowStepDto,
  WorkflowStepType,
} from './models/api.models';
import { AuthContextService } from './services/auth-context.service';
import { SubmissionApiService } from './services/submission-api.service';

type DetailTab = 'snapshots' | 'audit';

interface BannerNotice {
  type: 'success' | 'error';
  message: string;
}

@Component({
  selector: 'app-root',
  imports: [CommonModule, FormsModule, DatePipe],
  templateUrl: './app.html',
  styleUrl: './app.css',
})
export class App implements OnInit {
  private readonly api = inject(SubmissionApiService);
  protected readonly auth = inject(AuthContextService);

  // Directory & context state
  protected readonly countries = signal<CountryDto[]>([]);
  protected readonly apiConnected = signal(false);
  protected readonly loadingDirectory = signal(true);

  // List & filter state
  protected readonly submissions = signal<SubmissionSummaryDto[]>([]);
  protected readonly loadingList = signal(false);
  protected readonly filterCountry = signal<string>('');
  protected readonly filterStatus = signal<SubmissionStatus | ''>('');

  // Selected submission detail state
  protected readonly selectedId = signal<number | null>(null);
  protected readonly selectedSubmission = signal<SubmissionDetailDto | null>(null);
  protected readonly auditTrail = signal<AuditEntryDto[]>([]);
  protected readonly eligibleReviewers = signal<ReviewerDto[]>([]);
  protected readonly eligibleRecipients = signal<RecipientDto[]>([]);
  protected readonly loadingDetail = signal(false);
  protected readonly activeTab = signal<DetailTab>('snapshots');

  // Action busy & notification state
  protected readonly busyAction = signal(false);
  protected readonly notice = signal<BannerNotice | null>(null);

  // Create submission modal state
  protected readonly showCreateModal = signal(false);
  protected createCountryCode = '';
  protected createTitle = '';
  protected createDescription = '';

  // Step action form inputs
  protected selectedFile: File | null = null;
  protected selectedReviewerId = '';
  protected submitNotes = '';
  protected reviewComments = '';
  protected selectedRecipientId = '';
  protected distributionNotes = '';

  protected readonly statusOptions: SubmissionStatus[] = [
    SubmissionStatus.Draft,
    SubmissionStatus.InReview,
    SubmissionStatus.ReturnedForRevision,
    SubmissionStatus.Approved,
    SubmissionStatus.Completed,
  ];

  // Computed workflow helpers
  protected readonly editorCountries = computed(() => {
    const allowedCodes = new Set(this.auth.editorCountries());
    return this.countries().filter((c) => allowedCodes.has(c.code));
  });

  protected readonly decisionStep = computed<WorkflowStepDto | null>(() => {
    return (
      this.selectedSubmission()?.steps.find(
        (s) => s.stepType === WorkflowStepType.CountryDecision,
      ) ?? null
    );
  });

  protected readonly distributionStep = computed<WorkflowStepDto | null>(() => {
    return (
      this.selectedSubmission()?.steps.find(
        (s) => s.stepType === WorkflowStepType.CountryDistribution,
      ) ?? null
    );
  });

  protected readonly latestSnapshot = computed<DocumentSnapshotDto | null>(() => {
    const snaps = this.selectedSubmission()?.snapshots ?? [];
    return snaps.length > 0 ? snaps[snaps.length - 1] : null;
  });

  protected readonly isEditorForSelected = computed(() => {
    const sub = this.selectedSubmission();
    return sub ? this.auth.hasRole(sub.countryCode, CountryRole.CountryEditor) : false;
  });

  protected readonly isAssignedReviewerForSelected = computed(() => {
    const sub = this.selectedSubmission();
    const step = this.decisionStep();
    const userId = this.auth.activeUserId();
    if (!sub || !step || !userId) {
      return false;
    }
    return (
      this.auth.hasRole(sub.countryCode, CountryRole.CountryReviewer) &&
      step.assignedReviewerId === userId
    );
  });

  protected readonly canUploadOrSubmit = computed(() => {
    const sub = this.selectedSubmission();
    return (
      !!sub &&
      this.isEditorForSelected() &&
      (sub.status === SubmissionStatus.Draft ||
        sub.status === SubmissionStatus.ReturnedForRevision)
    );
  });

  protected readonly canReview = computed(() => {
    const sub = this.selectedSubmission();
    return (
      !!sub &&
      sub.status === SubmissionStatus.InReview &&
      this.isAssignedReviewerForSelected()
    );
  });

  protected readonly canDistribute = computed(() => {
    const sub = this.selectedSubmission();
    return !!sub && sub.status === SubmissionStatus.Approved && this.isEditorForSelected();
  });

  async ngOnInit(): Promise<void> {
    await this.initializeApp();
  }

  protected async initializeApp(): Promise<void> {
    this.loadingDirectory.set(true);
    this.clearNotice();

    try {
      const users = await firstValueFrom(this.api.listSeededUsers());
      this.auth.setUsers(users);
      this.apiConnected.set(true);
      await this.loadUserWorkspace();
    } catch (err) {
      this.apiConnected.set(false);
      this.showError(
        err,
        'Could not reach the backend API. Start CountryDocumentSubmission.Api (Visual Studio F5) and click Retry.',
      );
    } finally {
      this.loadingDirectory.set(false);
    }
  }

  protected async onPersonaChange(userId: string): Promise<void> {
    this.auth.setActiveUserId(userId);
    this.filterCountry.set('');
    this.clearNotice();
    await this.loadUserWorkspace();
  }

  protected async switchToUser(userId: string): Promise<void> {
    await this.onPersonaChange(userId);
    const user = this.auth.activeUser();
    if (user) {
      this.showSuccess(`Switched active persona to ${user.displayName} (${user.id}).`);
    }
  }

  protected async loadUserWorkspace(): Promise<void> {
    this.loadingList.set(true);
    try {
      const [countries, submissions] = await Promise.all([
        firstValueFrom(this.api.listCountries()),
        firstValueFrom(
          this.api.listSubmissions(
            this.filterCountry() || null,
            this.filterStatus() || null,
          ),
        ),
      ]);

      this.countries.set(countries);
      this.submissions.set(submissions);

      const currentId = this.selectedId();
      if (currentId && submissions.some((s) => s.id === currentId)) {
        await this.loadSubmissionDetail(currentId);
      } else if (submissions.length > 0) {
        await this.loadSubmissionDetail(submissions[0].id);
      } else {
        this.selectedId.set(null);
        this.selectedSubmission.set(null);
        this.auditTrail.set([]);
      }
    } catch (err) {
      this.showError(err, 'Failed to load workspace data.');
    } finally {
      this.loadingList.set(false);
    }
  }

  protected async applyFilters(): Promise<void> {
    await this.loadUserWorkspace();
  }

  protected async selectSubmission(id: number): Promise<void> {
    this.clearNotice();
    await this.loadSubmissionDetail(id);
  }

  protected async loadSubmissionDetail(id: number): Promise<void> {
    this.selectedId.set(id);
    this.loadingDetail.set(true);
    this.selectedFile = null;

    try {
      const [detail, audit] = await Promise.all([
        firstValueFrom(this.api.getSubmission(id)),
        firstValueFrom(this.api.getAuditTrail(id)),
      ]);

      this.selectedSubmission.set(detail);
      this.auditTrail.set(audit);

      const [reviewers, recipients] = await Promise.all([
        firstValueFrom(this.api.listReviewers(detail.countryCode)),
        firstValueFrom(this.api.listRecipients(detail.countryCode)),
      ]);

      this.eligibleReviewers.set(reviewers);
      this.eligibleRecipients.set(recipients);

      const existingReviewer = detail.steps.find(
        (s) => s.stepType === WorkflowStepType.CountryDecision,
      )?.assignedReviewerId;

      if (existingReviewer && reviewers.some((r) => r.id === existingReviewer)) {
        this.selectedReviewerId = existingReviewer;
      } else {
        this.selectedReviewerId = reviewers[0]?.id ?? '';
      }

      this.selectedRecipientId = recipients[0]?.id ?? '';
      this.submitNotes = '';
      this.reviewComments = '';
      this.distributionNotes = '';
    } catch (err) {
      this.selectedSubmission.set(null);
      this.auditTrail.set([]);
      this.showError(err, 'Unable to load submission details.');
    } finally {
      this.loadingDetail.set(false);
    }
  }

  protected openCreateModal(): void {
    const editable = this.editorCountries();
    if (editable.length === 0) {
      return;
    }
    this.createCountryCode = editable[0].code;
    this.createTitle = '';
    this.createDescription = '';
    this.showCreateModal.set(true);
  }

  protected closeCreateModal(): void {
    this.showCreateModal.set(false);
  }

  protected async submitCreateForm(): Promise<void> {
    if (!this.createCountryCode || !this.createTitle.trim()) {
      return;
    }

    this.busyAction.set(true);
    this.clearNotice();
    try {
      const created = await firstValueFrom(
        this.api.createSubmission({
          countryCode: this.createCountryCode,
          title: this.createTitle.trim(),
          description: this.createDescription.trim() || null,
        }),
      );

      this.showCreateModal.set(false);
      this.selectedId.set(created.id);
      this.showSuccess(`Created submission "${created.title}" (${created.countryCode}).`);
      await this.loadUserWorkspace();
    } catch (err) {
      this.showError(err, 'Failed to create submission.');
    } finally {
      this.busyAction.set(false);
    }
  }

  protected onFileSelected(event: Event): void {
    const input = event.target as HTMLInputElement;
    this.selectedFile = input.files && input.files.length > 0 ? input.files[0] : null;
  }

  protected async uploadWorkingDocument(fileInput: HTMLInputElement): Promise<void> {
    const sub = this.selectedSubmission();
    if (!sub || !this.selectedFile) {
      return;
    }

    this.busyAction.set(true);
    this.clearNotice();
    try {
      await firstValueFrom(this.api.uploadDocument(sub.id, this.selectedFile));
      const fileName = this.selectedFile.name;
      this.selectedFile = null;
      fileInput.value = '';
      this.showSuccess(`Uploaded working document "${fileName}".`);
      await this.refreshListAndDetail(sub.id);
    } catch (err) {
      this.showError(err, 'Document upload failed.');
    } finally {
      this.busyAction.set(false);
    }
  }

  protected async submitCountryDecision(): Promise<void> {
    const sub = this.selectedSubmission();
    if (!sub || !this.selectedReviewerId) {
      return;
    }

    this.busyAction.set(true);
    this.clearNotice();
    try {
      const updated = await firstValueFrom(
        this.api.submitDecision(sub.id, {
          reviewerId: this.selectedReviewerId,
          notes: this.submitNotes.trim() || null,
        }),
      );
      const version = updated.snapshots[updated.snapshots.length - 1]?.versionNumber;
      this.showSuccess(
        `Submitted snapshot v${version} for review by ${this.selectedReviewerId}.`,
      );
      await this.refreshListAndDetail(sub.id);
    } catch (err) {
      this.showError(err, 'Failed to submit Country Decision.');
    } finally {
      this.busyAction.set(false);
    }
  }

  protected async approveCountryDecision(): Promise<void> {
    const sub = this.selectedSubmission();
    if (!sub) {
      return;
    }

    this.busyAction.set(true);
    this.clearNotice();
    try {
      const updated = await firstValueFrom(
        this.api.approveDecision(sub.id, {
          comments: this.reviewComments.trim() || null,
        }),
      );
      const version = updated.steps.find(
        (s) => s.stepType === WorkflowStepType.CountryDecision,
      )?.approvedSnapshotVersion;
      this.showSuccess(`Approved snapshot v${version}. Ready for Country Distribution.`);
      await this.refreshListAndDetail(sub.id);
    } catch (err) {
      this.showError(err, 'Failed to approve submission.');
    } finally {
      this.busyAction.set(false);
    }
  }

  protected async returnCountryDecision(): Promise<void> {
    const sub = this.selectedSubmission();
    if (!sub) {
      return;
    }

    if (this.reviewComments.trim().length < 3) {
      this.notice.set({
        type: 'error',
        message: 'Please enter revision comments (at least 3 characters) before returning.',
      });
      return;
    }

    this.busyAction.set(true);
    this.clearNotice();
    try {
      await firstValueFrom(
        this.api.returnDecision(sub.id, {
          comments: this.reviewComments.trim(),
        }),
      );
      this.showSuccess('Returned submission to Country Editor for revision.');
      await this.refreshListAndDetail(sub.id);
    } catch (err) {
      this.showError(err, 'Failed to return submission.');
    } finally {
      this.busyAction.set(false);
    }
  }

  protected async completeDistribution(): Promise<void> {
    const sub = this.selectedSubmission();
    if (!sub || !this.selectedRecipientId) {
      return;
    }

    this.busyAction.set(true);
    this.clearNotice();
    try {
      await firstValueFrom(
        this.api.completeDistribution(sub.id, {
          recipientId: this.selectedRecipientId,
          notes: this.distributionNotes.trim() || null,
        }),
      );
      this.showSuccess('Country Distribution recorded. Submission is now complete.');
      await this.refreshListAndDetail(sub.id);
    } catch (err) {
      this.showError(err, 'Failed to complete Country Distribution.');
    } finally {
      this.busyAction.set(false);
    }
  }

  protected async downloadSnapshot(versionNumber: number, fallbackFileName: string): Promise<void> {
    const sub = this.selectedSubmission();
    if (!sub) {
      return;
    }
    try {
      const response = await firstValueFrom(this.api.downloadSnapshot(sub.id, versionNumber));
      this.triggerBlobDownload(response, fallbackFileName);
    } catch (err) {
      this.showError(err, `Failed to download snapshot v${versionNumber}.`);
    }
  }

  protected async downloadApprovedDocument(): Promise<void> {
    const sub = this.selectedSubmission();
    if (!sub) {
      return;
    }
    try {
      const response = await firstValueFrom(this.api.downloadApprovedDocument(sub.id));
      this.triggerBlobDownload(response, 'approved-document');
    } catch (err) {
      this.showError(err, 'Failed to download approved document.');
    }
  }

  protected formatUserOption(user: UserProfileDto): string {
    const roleSummary = user.roles
      .map(
        (r) =>
          `${r.countryCode}: ${r.role === CountryRole.CountryEditor ? 'Editor' : 'Reviewer'}`,
      )
      .join(', ');
    return `${user.displayName} (${user.id}) — ${roleSummary}`;
  }

  protected formatBytes(bytes: number): string {
    if (bytes < 1024) {
      return `${bytes} B`;
    }
    if (bytes < 1024 * 1024) {
      return `${(bytes / 1024).toFixed(1)} KB`;
    }
    return `${(bytes / (1024 * 1024)).toFixed(2)} MB`;
  }

  protected formatStatusLabel(value: string): string {
    return value.replace(/([a-z])([A-Z])/g, '$1 $2');
  }

  protected badgeClass(value: string): string {
    return `badge badge-${value.toLowerCase()}`;
  }

  protected findEditorUserIdForCountry(countryCode: string): string | null {
    const user = this.auth
      .users()
      .find((u) =>
        u.roles.some(
          (r) => r.countryCode === countryCode && r.role === CountryRole.CountryEditor,
        ),
      );
    return user?.id ?? null;
  }

  protected clearNotice(): void {
    this.notice.set(null);
  }

  private async refreshListAndDetail(id: number): Promise<void> {
    const submissions = await firstValueFrom(
      this.api.listSubmissions(this.filterCountry() || null, this.filterStatus() || null),
    );
    this.submissions.set(submissions);
    await this.loadSubmissionDetail(id);
  }

  private triggerBlobDownload(response: HttpResponse<Blob>, fallbackName: string): void {
    const blob = response.body;
    if (!blob) {
      return;
    }

    const disposition = response.headers.get('Content-Disposition') ?? '';
    const match = /filename\*?=(?:UTF-8''|")?([^";\n]+)/i.exec(disposition);
    const fileName = match ? decodeURIComponent(match[1].replace(/"/g, '')) : fallbackName;

    const url = URL.createObjectURL(blob);
    const anchor = document.createElement('a');
    anchor.href = url;
    anchor.download = fileName;
    anchor.click();
    URL.revokeObjectURL(url);
  }

  private showSuccess(message: string): void {
    this.notice.set({ type: 'success', message });
  }

  private showError(err: unknown, fallback: string): void {
    if (err instanceof HttpErrorResponse) {
      const problem = err.error as ProblemDetails | string | null;
      if (problem && typeof problem === 'object') {
        if (problem.detail) {
          this.notice.set({ type: 'error', message: `${problem.detail} (HTTP ${err.status})` });
          return;
        }
        if (problem.errors) {
          const flat = Object.values(problem.errors).flat().join(' ');
          if (flat) {
            this.notice.set({ type: 'error', message: `${flat} (HTTP ${err.status})` });
            return;
          }
        }
      }
      if (err.status === 0) {
        this.notice.set({ type: 'error', message: fallback });
        return;
      }
      this.notice.set({ type: 'error', message: `${fallback} (HTTP ${err.status})` });
      return;
    }

    this.notice.set({ type: 'error', message: fallback });
  }
}
