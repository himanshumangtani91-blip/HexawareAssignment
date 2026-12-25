using System.Net;
using System.Net.Http.Json;
using CountryDocumentSubmission.Api.Dto;

namespace CountryDocumentSubmission.Tests.Integration;

/// <summary>
/// Workflow rules and validation tests making sure steps cannot be skipped, repeated,
/// or tampered with out of order, and invalid files are rejected.
/// </summary>
[Collection("IntegrationDatabase")]
public sealed class WorkflowRulesAndValidationTests
{
    /// <summary>
    /// Checks that an Editor cannot submit Step 1 (Country Decision) before uploading a document (422).
    /// </summary>
    [Fact]
    public async Task CannotSubmitDecisionWithoutUploadingDocument_Returns422()
    {
        using var factory = new TestApiFactory();
        using var editor = factory.CreateClientAs("editor-frd-1");

        // Create a submission without uploading any file.
        var submission = await factory.CreateSubmissionAsync(editor, "FRD", "Missing Document Check");

        // Trying to submit immediately should fail with 422 Unprocessable Entity.
        var submitResp = await editor.PostAsJsonAsync(
            $"/api/submissions/{submission.Id}/decision/submit",
            new SubmitDecisionRequest { ReviewerId = "reviewer-frd-1" },
            TestApiFactory.JsonOptions);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, submitResp.StatusCode);
    }

    /// <summary>
    /// Checks that Step 2 (Country Distribution) can ONLY run after Step 1 is Approved — and only ONCE:
    /// blocked in Draft (409), blocked in InReview (409), blocked in ReturnedForRevision (409),
    /// succeeds once after Approved (200), and blocked if attempted a second time (409).
    /// </summary>
    [Fact]
    public async Task CannotCompleteDistributionBeforeApprovalOrTwice_Returns409()
    {
        using var factory = new TestApiFactory();
        using var editor = factory.CreateClientAs("editor-frd-1");
        using var reviewer = factory.CreateClientAs("reviewer-frd-1");

        var submission = await factory.CreateSubmissionAsync(editor, "FRD", "Step Ordering Guard");

        // 1. Try to complete Step 2 while still in Draft -> blocked (409 Conflict).
        var fromDraft = await editor.PostAsJsonAsync(
            $"/api/submissions/{submission.Id}/distribution/complete",
            new CompleteDistributionRequest { RecipientId = "rcp-frd-ministry" },
            TestApiFactory.JsonOptions);
        Assert.Equal(HttpStatusCode.Conflict, fromDraft.StatusCode);

        // 2. Upload and submit Step 1, then try to complete Step 2 while still InReview -> blocked (409).
        (await TestApiFactory.UploadDocumentAsync(editor, submission.Id, "doc.txt", "body")).EnsureSuccessStatusCode();
        (await editor.PostAsJsonAsync(
            $"/api/submissions/{submission.Id}/decision/submit",
            new SubmitDecisionRequest { ReviewerId = "reviewer-frd-1" },
            TestApiFactory.JsonOptions)).EnsureSuccessStatusCode();

        var fromInReview = await editor.PostAsJsonAsync(
            $"/api/submissions/{submission.Id}/distribution/complete",
            new CompleteDistributionRequest { RecipientId = "rcp-frd-ministry" },
            TestApiFactory.JsonOptions);
        Assert.Equal(HttpStatusCode.Conflict, fromInReview.StatusCode);

        // 3. Reviewer returns Step 1, then try to complete Step 2 while ReturnedForRevision -> blocked (409).
        (await reviewer.PostAsJsonAsync(
            $"/api/submissions/{submission.Id}/decision/return",
            new ReturnDecisionRequest { Comments = "Needs edits." },
            TestApiFactory.JsonOptions)).EnsureSuccessStatusCode();

        var fromReturned = await editor.PostAsJsonAsync(
            $"/api/submissions/{submission.Id}/distribution/complete",
            new CompleteDistributionRequest { RecipientId = "rcp-frd-ministry" },
            TestApiFactory.JsonOptions);
        Assert.Equal(HttpStatusCode.Conflict, fromReturned.StatusCode);

        // 4. Resubmit and approve Step 1 -> now completing Step 2 succeeds once (200)...
        (await editor.PostAsJsonAsync(
            $"/api/submissions/{submission.Id}/decision/submit",
            new SubmitDecisionRequest { ReviewerId = "reviewer-frd-1" },
            TestApiFactory.JsonOptions)).EnsureSuccessStatusCode();
        (await reviewer.PostAsJsonAsync(
            $"/api/submissions/{submission.Id}/decision/approve",
            new ApproveDecisionRequest(),
            TestApiFactory.JsonOptions)).EnsureSuccessStatusCode();

        var firstDist = await editor.PostAsJsonAsync(
            $"/api/submissions/{submission.Id}/distribution/complete",
            new CompleteDistributionRequest { RecipientId = "rcp-frd-ministry" },
            TestApiFactory.JsonOptions);
        Assert.Equal(HttpStatusCode.OK, firstDist.StatusCode);

        // 5. ...and trying to complete Step 2 a second time is blocked (409 Conflict).
        var secondDist = await editor.PostAsJsonAsync(
            $"/api/submissions/{submission.Id}/distribution/complete",
            new CompleteDistributionRequest { RecipientId = "rcp-frd-cabinet" },
            TestApiFactory.JsonOptions);
        Assert.Equal(HttpStatusCode.Conflict, secondDist.StatusCode);
    }

    /// <summary>
    /// Checks that once a submission is sent for review (InReview) or Approved,
    /// the Editor is locked out from uploading or changing the document (409 Conflict).
    /// </summary>
    [Fact]
    public async Task CannotUploadDocumentWhileInReviewOrAfterApproval_Returns409()
    {
        using var factory = new TestApiFactory();
        using var editor = factory.CreateClientAs("editor-frd-1");
        using var reviewer = factory.CreateClientAs("reviewer-frd-1");

        // Upload v1 and submit it for review.
        var submission = await factory.CreateSubmissionAsync(editor, "FRD", "Document Lock Guard");
        (await TestApiFactory.UploadDocumentAsync(editor, submission.Id, "v1.txt", "body")).EnsureSuccessStatusCode();
        (await editor.PostAsJsonAsync(
            $"/api/submissions/{submission.Id}/decision/submit",
            new SubmitDecisionRequest { ReviewerId = "reviewer-frd-1" },
            TestApiFactory.JsonOptions)).EnsureSuccessStatusCode();

        // Trying to upload a different file while the reviewer is reviewing -> blocked (409).
        Assert.Equal(
            HttpStatusCode.Conflict,
            (await TestApiFactory.UploadDocumentAsync(editor, submission.Id, "v2.txt", "tamper")).StatusCode);

        // Reviewer approves -> trying to upload a new file after approval -> still blocked (409).
        (await reviewer.PostAsJsonAsync(
            $"/api/submissions/{submission.Id}/decision/approve",
            new ApproveDecisionRequest(),
            TestApiFactory.JsonOptions)).EnsureSuccessStatusCode();

        Assert.Equal(
            HttpStatusCode.Conflict,
            (await TestApiFactory.UploadDocumentAsync(editor, submission.Id, "v3.txt", "tamper")).StatusCode);
    }
}
