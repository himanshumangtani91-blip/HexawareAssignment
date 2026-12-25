import { HttpClient, HttpParams, HttpResponse } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import {
  ApproveDecisionRequest,
  AuditEntryDto,
  CompleteDistributionRequest,
  CountryDto,
  CreateSubmissionRequest,
  DocumentSnapshotDto,
  RecipientDto,
  ReturnDecisionRequest,
  ReviewerDto,
  SubmissionDetailDto,
  SubmissionStatus,
  SubmissionSummaryDto,
  SubmitDecisionRequest,
  UserProfileDto,
} from '../models/api.models';

@Injectable({ providedIn: 'root' })
export class SubmissionApiService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = '/api';

  listSeededUsers(): Observable<UserProfileDto[]> {
    return this.http.get<UserProfileDto[]>(`${this.baseUrl}/directory/users`);
  }

  getCurrentUser(): Observable<UserProfileDto> {
    return this.http.get<UserProfileDto>(`${this.baseUrl}/me`);
  }

  listCountries(): Observable<CountryDto[]> {
    return this.http.get<CountryDto[]>(`${this.baseUrl}/countries`);
  }

  listReviewers(countryCode: string): Observable<ReviewerDto[]> {
    return this.http.get<ReviewerDto[]>(
      `${this.baseUrl}/countries/${encodeURIComponent(countryCode)}/reviewers`,
    );
  }

  listRecipients(countryCode: string): Observable<RecipientDto[]> {
    return this.http.get<RecipientDto[]>(
      `${this.baseUrl}/countries/${encodeURIComponent(countryCode)}/recipients`,
    );
  }

  listSubmissions(
    countryCode?: string | null,
    status?: SubmissionStatus | null,
  ): Observable<SubmissionSummaryDto[]> {
    let params = new HttpParams();
    if (countryCode) {
      params = params.set('countryCode', countryCode);
    }
    if (status) {
      params = params.set('status', status);
    }
    return this.http.get<SubmissionSummaryDto[]>(`${this.baseUrl}/submissions`, { params });
  }

  getSubmission(id: number): Observable<SubmissionDetailDto> {
    return this.http.get<SubmissionDetailDto>(`${this.baseUrl}/submissions/${id}`);
  }

  createSubmission(request: CreateSubmissionRequest): Observable<SubmissionDetailDto> {
    return this.http.post<SubmissionDetailDto>(`${this.baseUrl}/submissions`, request);
  }

  uploadDocument(id: number, file: File): Observable<SubmissionDetailDto> {
    const formData = new FormData();
    formData.append('file', file, file.name);
    return this.http.post<SubmissionDetailDto>(`${this.baseUrl}/submissions/${id}/document`, formData);
  }

  submitDecision(id: number, request: SubmitDecisionRequest): Observable<SubmissionDetailDto> {
    return this.http.post<SubmissionDetailDto>(
      `${this.baseUrl}/submissions/${id}/decision/submit`,
      request,
    );
  }

  approveDecision(id: number, request: ApproveDecisionRequest): Observable<SubmissionDetailDto> {
    return this.http.post<SubmissionDetailDto>(
      `${this.baseUrl}/submissions/${id}/decision/approve`,
      request,
    );
  }

  returnDecision(id: number, request: ReturnDecisionRequest): Observable<SubmissionDetailDto> {
    return this.http.post<SubmissionDetailDto>(
      `${this.baseUrl}/submissions/${id}/decision/return`,
      request,
    );
  }

  completeDistribution(
    id: number,
    request: CompleteDistributionRequest,
  ): Observable<SubmissionDetailDto> {
    return this.http.post<SubmissionDetailDto>(
      `${this.baseUrl}/submissions/${id}/distribution/complete`,
      request,
    );
  }

  getSnapshots(id: number): Observable<DocumentSnapshotDto[]> {
    return this.http.get<DocumentSnapshotDto[]>(`${this.baseUrl}/submissions/${id}/snapshots`);
  }

  getAuditTrail(id: number): Observable<AuditEntryDto[]> {
    return this.http.get<AuditEntryDto[]>(`${this.baseUrl}/submissions/${id}/audit`);
  }

  downloadSnapshot(id: number, versionNumber: number): Observable<HttpResponse<Blob>> {
    return this.http.get(`${this.baseUrl}/submissions/${id}/snapshots/${versionNumber}/download`, {
      observe: 'response',
      responseType: 'blob',
    });
  }

  downloadApprovedDocument(id: number): Observable<HttpResponse<Blob>> {
    return this.http.get(`${this.baseUrl}/submissions/${id}/approved-document`, {
      observe: 'response',
      responseType: 'blob',
    });
  }
}
