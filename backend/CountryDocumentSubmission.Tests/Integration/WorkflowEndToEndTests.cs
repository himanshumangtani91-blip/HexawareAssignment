using System.Net;
using System.Net.Http.Json;
using CountryDocumentSubmission.Api.Constants;
using CountryDocumentSubmission.Api.Dto;
using CountryDocumentSubmission.Api.Enums;

namespace CountryDocumentSubmission.Tests.Integration;

/// <summary>
/// End-to-end tests that walk through the complete real-life document workflow from start to finish:
/// creating submissions, uploading files, freezing immutable snapshots, returning/resubmitting,
/// approving, distributing, downloading files, and checking the audit trail.
/// </summary>
[Collection("IntegrationDatabase")]
public sealed class WorkflowEndToEndTests
{
    /// <summary>
    /// Tests the normal "happy path" from start to finish:
    /// Editor creates submission -> uploads document -> submits Step 1 -> Assigned Reviewer approves ->
    /// Editor completes Step 2 (distribution) -> checks downloaded file and full 5-event audit history.
    /// </summary>
    [Fact]
    public async Task FullHappyPath_CreateUploadSubmitApproveDistribute_CompletesWorkflowAndRecordsAuditTrail()
    {
        using var factory = new TestApiFactory();
        using var editor = factory.CreateClientAs("editor-frd-1");
        using var reviewer = factory.CreateClientAs("reviewer-frd-1");

        // Step 1: Editor creates a submission. Verify it starts as Draft with the fixed 2-step workflow
        // (Step 1 = Country Decision, Step 2 = Country Distribution), both NotStarted.
        var created = await factory.CreateSubmissionAsync(editor, "FRD", "Freedonia Energy Pact Decision");
        Assert.Equal(SubmissionStatus.Draft, created.Status);
        Assert.Equal("FRD", created.CountryCode);
        Assert.Equal(2, created.Steps.Count);
        Assert.Equal(WorkflowStepType.CountryDecision, created.Steps[0].StepType);
        Assert.Equal(1, created.Steps[0].StepOrder);
        Assert.Equal(StepStatusNames.NotStarted, created.Steps[0].Status);
        Assert.Equal(WorkflowStepType.CountryDistribution, created.Steps[1].StepType);
        Assert.Equal(2, created.Steps[1].StepOrder);
        Assert.Equal(StepStatusNames.NotStarted, created.Steps[1].Status);

        // Step 2: Editor uploads a working draft document.
        // Because it hasn't been submitted yet, WorkingDocument is filled but Snapshots is still empty.
        const string documentBody = "Freedonia Energy Pact Decision - Final Draft Content.";
        var uploadResp = await TestApiFactory.UploadDocumentAsync(editor, created.Id, "energy-pact.txt", documentBody);
        Assert.Equal(HttpStatusCode.OK, uploadResp.StatusCode);
        var afterUpload = (await uploadResp.Content.ReadFromJsonAsync<SubmissionDetailDto>(TestApiFactory.JsonOptions))!;
        Assert.NotNull(afterUpload.WorkingDocument);
        Assert.Equal("energy-pact.txt", afterUpload.WorkingDocument!.FileName);
        Assert.Empty(afterUpload.Snapshots);

        // Step 3: Editor submits Step 1 (Country Decision) to reviewer-frd-1.
        // This freezes the draft into Snapshot v1 (Pending) and moves the submission to InReview.
        var submitResp = await editor.PostAsJsonAsync(
            $"/api/submissions/{created.Id}/decision/submit",
            new SubmitDecisionRequest { ReviewerId = "reviewer-frd-1", Notes = "Ready for decision review." },
            TestApiFactory.JsonOptions);
        Assert.Equal(HttpStatusCode.OK, submitResp.StatusCode);
        var afterSubmit = (await submitResp.Content.ReadFromJsonAsync<SubmissionDetailDto>(TestApiFactory.JsonOptions))!;
        Assert.Equal(SubmissionStatus.InReview, afterSubmit.Status);
        Assert.Equal(StepStatusNames.InReview, afterSubmit.Steps[0].Status);
        Assert.Equal("reviewer-frd-1", afterSubmit.Steps[0].AssignedReviewerId);
        Assert.Single(afterSubmit.Snapshots);
        Assert.Equal(1, afterSubmit.Snapshots[0].VersionNumber);
        Assert.Equal(DecisionOutcome.Pending, afterSubmit.Snapshots[0].Outcome);

        // Step 4: The assigned Reviewer approves Snapshot v1.
        // Verify Step 1 becomes Approved and permanently pins Snapshot v1 as the ApprovedSnapshot.
        var approveResp = await reviewer.PostAsJsonAsync(
            $"/api/submissions/{created.Id}/decision/approve",
            new ApproveDecisionRequest { Comments = "Looks solid. Approved." },
            TestApiFactory.JsonOptions);
        Assert.Equal(HttpStatusCode.OK, approveResp.StatusCode);
        var afterApprove = (await approveResp.Content.ReadFromJsonAsync<SubmissionDetailDto>(TestApiFactory.JsonOptions))!;
        Assert.Equal(SubmissionStatus.Approved, afterApprove.Status);
        Assert.Equal(StepStatusNames.Approved, afterApprove.Steps[0].Status);
        Assert.Equal(afterApprove.Snapshots[0].Id, afterApprove.Steps[0].ApprovedSnapshotId);
        Assert.Equal(1, afterApprove.Steps[0].ApprovedSnapshotVersion);
        Assert.Equal(DecisionOutcome.Approved, afterApprove.Snapshots[0].Outcome);
        Assert.Equal("reviewer-frd-1", afterApprove.Snapshots[0].ReviewedByUserId);

        // Step 5: Editor completes Step 2 (Country Distribution) by choosing a Freedonia recipient.
        // Verify the submission becomes Completed and Step 2 records both the recipient and the approved snapshot.
        var distResp = await editor.PostAsJsonAsync(
            $"/api/submissions/{created.Id}/distribution/complete",
            new CompleteDistributionRequest { RecipientId = "rcp-frd-ministry", Notes = "Logged distribution." },
            TestApiFactory.JsonOptions);
        Assert.Equal(HttpStatusCode.OK, distResp.StatusCode);
        var completed = (await distResp.Content.ReadFromJsonAsync<SubmissionDetailDto>(TestApiFactory.JsonOptions))!;
        Assert.Equal(SubmissionStatus.Completed, completed.Status);
        Assert.Equal(StepStatusNames.Completed, completed.Steps[1].Status);
        Assert.Equal("rcp-frd-ministry", completed.Steps[1].RecipientId);
        Assert.Equal(completed.Snapshots[0].Id, completed.Steps[1].ApprovedSnapshotId);

        // Step 6: Download the approved document and verify its bytes match the original file we uploaded.
        var downloadResp = await editor.GetAsync($"/api/submissions/{created.Id}/approved-document");
        Assert.Equal(HttpStatusCode.OK, downloadResp.StatusCode);
        var downloadedContent = await downloadResp.Content.ReadAsStringAsync();
        Assert.Equal(documentBody, downloadedContent);

        // Step 7: Fetch the audit trail and confirm all 5 actions were logged in the exact order they happened.
        var audit = await editor.GetFromJsonAsync<List<AuditEntryDto>>(
            $"/api/submissions/{created.Id}/audit",
            TestApiFactory.JsonOptions);

        Assert.NotNull(audit);
        Assert.Equal(
            [
                AuditEventType.SubmissionCreated,
                AuditEventType.DocumentUploaded,
                AuditEventType.DecisionSubmitted,
                AuditEventType.DecisionApproved,
                AuditEventType.DistributionCompleted
            ],
            audit!.Select(a => a.EventType).ToArray());

        Assert.Equal("editor-frd-1", audit[0].ActorUserId);
        Assert.Equal("reviewer-frd-1", audit[2].TargetUserId);
        Assert.Equal(1, audit[2].SnapshotVersion);
        Assert.Equal("reviewer-frd-1", audit[3].ActorUserId);
        Assert.Equal("rcp-frd-ministry", audit[4].RecipientId);
        Assert.Equal(1, audit[4].SnapshotVersion);
    }

    /// <summary>
    /// Tests the return-and-resubmit revision loop:
    /// Editor submits v1 -> Reviewer 1 returns it with feedback -> Editor uploads revised v2 and reassigns to Reviewer 2 ->
    /// Reviewer 1 is blocked from approving round 2 -> Reviewer 2 approves v2.
    /// Confirms BOTH v1 and v2 stay untouched in history with their original file bytes, and Step 1 pins v2 as approved.
    /// </summary>
    [Fact]
    public async Task ReturnAndResubmit_PreservesImmutableSnapshotHistoryAndPinsApprovedVersion()
    {
        using var factory = new TestApiFactory();
        using var editor = factory.CreateClientAs("editor-frd-1");
        using var reviewer1 = factory.CreateClientAs("reviewer-frd-1");
        using var reviewer2 = factory.CreateClientAs("reviewer-frd-2");

        var submission = await factory.CreateSubmissionAsync(editor, "FRD", "Freedonia Budget Allocation");

        // Round 1: Editor uploads v1 and submits it to Reviewer 1.
        const string v1Content = "Budget Draft v1 - missing annex A.";
        (await TestApiFactory.UploadDocumentAsync(editor, submission.Id, "budget-v1.txt", v1Content)).EnsureSuccessStatusCode();
        (await editor.PostAsJsonAsync(
            $"/api/submissions/{submission.Id}/decision/submit",
            new SubmitDecisionRequest { ReviewerId = "reviewer-frd-1", Notes = "First draft." },
            TestApiFactory.JsonOptions)).EnsureSuccessStatusCode();

        // Reviewer 1 returns v1 for revision with comments.
        // Verify status becomes ReturnedForRevision, nothing is approved yet, and v1 keeps the return comment.
        var returnResp = await reviewer1.PostAsJsonAsync(
            $"/api/submissions/{submission.Id}/decision/return",
            new ReturnDecisionRequest { Comments = "Please attach Annex A figures." },
            TestApiFactory.JsonOptions);
        Assert.Equal(HttpStatusCode.OK, returnResp.StatusCode);
        var returned = (await returnResp.Content.ReadFromJsonAsync<SubmissionDetailDto>(TestApiFactory.JsonOptions))!;
        Assert.Equal(SubmissionStatus.ReturnedForRevision, returned.Status);
        Assert.Equal(StepStatusNames.Returned, returned.Steps[0].Status);
        Assert.Null(returned.Steps[0].ApprovedSnapshotId);
        Assert.Equal(DecisionOutcome.Returned, returned.Snapshots[0].Outcome);
        Assert.Equal("Please attach Annex A figures.", returned.Snapshots[0].ReviewComments);

        // Round 2: Editor uploads revised file v2 and resubmits to a different reviewer (Reviewer 2).
        const string v2Content = "Budget Draft v2 - Annex A figures included.";
        (await TestApiFactory.UploadDocumentAsync(editor, submission.Id, "budget-v2.txt", v2Content)).EnsureSuccessStatusCode();
        var resubmitResp = await editor.PostAsJsonAsync(
            $"/api/submissions/{submission.Id}/decision/submit",
            new SubmitDecisionRequest { ReviewerId = "reviewer-frd-2", Notes = "Added Annex A." },
            TestApiFactory.JsonOptions);
        Assert.Equal(HttpStatusCode.OK, resubmitResp.StatusCode);

        // Because Round 2 is now assigned to Reviewer 2, Reviewer 1 should get 403 Forbidden if they try to approve.
        var oldReviewerAttempt = await reviewer1.PostAsJsonAsync(
            $"/api/submissions/{submission.Id}/decision/approve",
            new ApproveDecisionRequest { Comments = "Attempting to approve reassigned step." },
            TestApiFactory.JsonOptions);
        Assert.Equal(HttpStatusCode.Forbidden, oldReviewerAttempt.StatusCode);

        // Reviewer 2 approves Round 2 (Snapshot v2).
        var approveResp = await reviewer2.PostAsJsonAsync(
            $"/api/submissions/{submission.Id}/decision/approve",
            new ApproveDecisionRequest { Comments = "Annex A verified. Approved." },
            TestApiFactory.JsonOptions);
        Assert.Equal(HttpStatusCode.OK, approveResp.StatusCode);
        var approved = (await approveResp.Content.ReadFromJsonAsync<SubmissionDetailDto>(TestApiFactory.JsonOptions))!;

        // Verify both v1 (Returned) and v2 (Approved) exist in history with different SHA-256 hashes,
        // and Step 1 pins Snapshot v2 as the approved version.
        Assert.Equal(2, approved.Snapshots.Count);
        var snap1 = approved.Snapshots[0];
        var snap2 = approved.Snapshots[1];

        Assert.Equal(1, snap1.VersionNumber);
        Assert.Equal("budget-v1.txt", snap1.FileName);
        Assert.Equal(DecisionOutcome.Returned, snap1.Outcome);
        Assert.Equal("reviewer-frd-1", snap1.ReviewedByUserId);

        Assert.Equal(2, snap2.VersionNumber);
        Assert.Equal("budget-v2.txt", snap2.FileName);
        Assert.Equal(DecisionOutcome.Approved, snap2.Outcome);
        Assert.Equal("reviewer-frd-2", snap2.ReviewedByUserId);

        Assert.NotEqual(snap1.Sha256Hash, snap2.Sha256Hash);
        Assert.Equal(snap2.Id, approved.Steps[0].ApprovedSnapshotId);
        Assert.Equal(2, approved.Steps[0].ApprovedSnapshotVersion);

        // Download v1, v2, and the approved document to prove v1's original file was never overwritten.
        var v1Download = await editor.GetStringAsync($"/api/submissions/{submission.Id}/snapshots/1/download");
        var v2Download = await editor.GetStringAsync($"/api/submissions/{submission.Id}/snapshots/2/download");
        var approvedDownload = await editor.GetStringAsync($"/api/submissions/{submission.Id}/approved-document");

        Assert.Equal(v1Content, v1Download);
        Assert.Equal(v2Content, v2Download);
        Assert.Equal(v2Content, approvedDownload);

        // Verify the audit trail recorded every step of both rounds in order.
        var audit = await editor.GetFromJsonAsync<List<AuditEntryDto>>(
            $"/api/submissions/{submission.Id}/audit",
            TestApiFactory.JsonOptions);
        Assert.NotNull(audit);
        Assert.Equal(
            [
                AuditEventType.SubmissionCreated,
                AuditEventType.DocumentUploaded,
                AuditEventType.DecisionSubmitted,
                AuditEventType.DecisionReturned,
                AuditEventType.DocumentUploaded,
                AuditEventType.DecisionResubmitted,
                AuditEventType.DecisionApproved
            ],
            audit!.Select(a => a.EventType).ToArray());
    }
}
