using System.Net;
using System.Net.Http.Json;
using CountryDocumentSubmission.Api.Dto;

namespace CountryDocumentSubmission.Tests.Integration;

/// <summary>
/// Security and permission tests verifying all role and country-scoping rules:
/// - Unauthenticated callers get 401 Unauthorized.
/// - Only Country Editors can create, upload, submit, and distribute.
/// - Only the assigned Country Reviewer for that country can approve or return.
/// - Users from one country cannot see or touch another country's submissions.
/// </summary>
[Collection("IntegrationDatabase")]
public sealed class AuthorizationTests
{
    /// <summary>
    /// Checks that requests with no X-User-Id header, or with an unknown user ID,
    /// are rejected with 401 Unauthorized.
    /// </summary>
    [Fact]
    public async Task MissingOrUnknownUserHeader_Returns401Unauthorized()
    {
        using var factory = new TestApiFactory();
        using var anonymous = factory.CreateClientAs(null);
        using var unknown = factory.CreateClientAs("nonexistent-user");

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/submissions")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await unknown.GetAsync("/api/submissions")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/me")).StatusCode);
    }

    /// <summary>
    /// Checks that a Country Reviewer is blocked (403 Forbidden) from doing any Editor-only action:
    /// creating a submission, uploading a document, submitting Step 1, or completing Step 2 distribution.
    /// </summary>
    [Fact]
    public async Task CountryReviewer_CannotPerformEditorActions_Returns403Forbidden()
    {
        using var factory = new TestApiFactory();
        using var editor = factory.CreateClientAs("editor-frd-1");
        using var reviewer = factory.CreateClientAs("reviewer-frd-1");

        // 1. Reviewer tries to create a submission -> blocked (403).
        var createResp = await reviewer.PostAsJsonAsync(
            "/api/submissions",
            new CreateSubmissionRequest { CountryCode = "FRD", Title = "Unauthorized Create" },
            TestApiFactory.JsonOptions);
        Assert.Equal(HttpStatusCode.Forbidden, createResp.StatusCode);

        // Editor creates a valid submission so we can test the remaining actions.
        var submission = await factory.CreateSubmissionAsync(editor, "FRD", "Editor-Only Actions Test");

        // 2. Reviewer tries to upload a document -> blocked (403).
        var uploadResp = await TestApiFactory.UploadDocumentAsync(reviewer, submission.Id, "doc.txt", "content");
        Assert.Equal(HttpStatusCode.Forbidden, uploadResp.StatusCode);

        // 3. Editor uploads a document, then Reviewer tries to submit Step 1 -> blocked (403).
        (await TestApiFactory.UploadDocumentAsync(editor, submission.Id, "doc.txt", "content")).EnsureSuccessStatusCode();
        var submitResp = await reviewer.PostAsJsonAsync(
            $"/api/submissions/{submission.Id}/decision/submit",
            new SubmitDecisionRequest { ReviewerId = "reviewer-frd-2" },
            TestApiFactory.JsonOptions);
        Assert.Equal(HttpStatusCode.Forbidden, submitResp.StatusCode);

        // 4. Editor submits and Reviewer approves, then Reviewer tries to complete Step 2 distribution -> blocked (403).
        (await editor.PostAsJsonAsync(
            $"/api/submissions/{submission.Id}/decision/submit",
            new SubmitDecisionRequest { ReviewerId = "reviewer-frd-1" },
            TestApiFactory.JsonOptions)).EnsureSuccessStatusCode();
        (await reviewer.PostAsJsonAsync(
            $"/api/submissions/{submission.Id}/decision/approve",
            new ApproveDecisionRequest(),
            TestApiFactory.JsonOptions)).EnsureSuccessStatusCode();

        var distResp = await reviewer.PostAsJsonAsync(
            $"/api/submissions/{submission.Id}/distribution/complete",
            new CompleteDistributionRequest { RecipientId = "rcp-frd-ministry" },
            TestApiFactory.JsonOptions);
        Assert.Equal(HttpStatusCode.Forbidden, distResp.StatusCode);
    }

    /// <summary>
    /// Checks that Country Editors (both the submitting editor and another editor in the same country)
    /// are blocked (403 Forbidden) from approving or returning a decision step.
    /// </summary>
    [Fact]
    public async Task CountryEditor_CannotApproveOrReturnDecision_Returns403Forbidden()
    {
        using var factory = new TestApiFactory();
        using var editor1 = factory.CreateClientAs("editor-frd-1");
        using var editor2 = factory.CreateClientAs("editor-frd-2");

        // Editor 1 creates, uploads, and submits to reviewer-frd-1.
        var submission = await factory.CreateSubmissionAsync(editor1, "FRD", "Editor Review Block");
        (await TestApiFactory.UploadDocumentAsync(editor1, submission.Id, "doc.txt", "body")).EnsureSuccessStatusCode();
        (await editor1.PostAsJsonAsync(
            $"/api/submissions/{submission.Id}/decision/submit",
            new SubmitDecisionRequest { ReviewerId = "reviewer-frd-1" },
            TestApiFactory.JsonOptions)).EnsureSuccessStatusCode();

        // Editor 1 cannot approve their own submission (403).
        Assert.Equal(HttpStatusCode.Forbidden, (await editor1.PostAsJsonAsync(
            $"/api/submissions/{submission.Id}/decision/approve",
            new ApproveDecisionRequest(),
            TestApiFactory.JsonOptions)).StatusCode);

        // Editor 2 (even in the same country) cannot return the submission either (403).
        Assert.Equal(HttpStatusCode.Forbidden, (await editor2.PostAsJsonAsync(
            $"/api/submissions/{submission.Id}/decision/return",
            new ReturnDecisionRequest { Comments = "Not allowed" },
            TestApiFactory.JsonOptions)).StatusCode);
    }

    /// <summary>
    /// Checks that even another valid Country Reviewer in the SAME country cannot approve or return
    /// a submission unless they are the specific reviewer assigned to it (403 Forbidden).
    /// </summary>
    [Fact]
    public async Task UnassignedReviewerInSameCountry_CannotApproveOrReturn_Returns403Forbidden()
    {
        using var factory = new TestApiFactory();
        using var editor = factory.CreateClientAs("editor-frd-1");
        using var unassignedReviewer = factory.CreateClientAs("reviewer-frd-2");

        // Submission is assigned to reviewer-frd-1 (NOT reviewer-frd-2).
        var submission = await factory.CreateSubmissionAsync(editor, "FRD", "Assigned Reviewer Only");
        (await TestApiFactory.UploadDocumentAsync(editor, submission.Id, "doc.txt", "body")).EnsureSuccessStatusCode();
        (await editor.PostAsJsonAsync(
            $"/api/submissions/{submission.Id}/decision/submit",
            new SubmitDecisionRequest { ReviewerId = "reviewer-frd-1" },
            TestApiFactory.JsonOptions)).EnsureSuccessStatusCode();

        // reviewer-frd-2 tries to approve -> blocked (403).
        var approveAttempt = await unassignedReviewer.PostAsJsonAsync(
            $"/api/submissions/{submission.Id}/decision/approve",
            new ApproveDecisionRequest(),
            TestApiFactory.JsonOptions);
        Assert.Equal(HttpStatusCode.Forbidden, approveAttempt.StatusCode);

        // reviewer-frd-2 tries to return -> blocked (403).
        var returnAttempt = await unassignedReviewer.PostAsJsonAsync(
            $"/api/submissions/{submission.Id}/decision/return",
            new ReturnDecisionRequest { Comments = "Trying to return unassigned submission." },
            TestApiFactory.JsonOptions);
        Assert.Equal(HttpStatusCode.Forbidden, returnAttempt.StatusCode);
    }

    /// <summary>
    /// Checks strict country isolation:
    /// A Freedonia (FRD) submission must be completely invisible to Sylvania (SLV) users in listings,
    /// and every direct API call by Sylvania users (view, download, audit, reviewers, recipients, approve) returns 403 Forbidden.
    /// </summary>
    [Fact]
    public async Task CrossCountryUsers_AreBlockedAcrossAllEndpointsAndListings()
    {
        using var factory = new TestApiFactory();
        using var frdEditor = factory.CreateClientAs("editor-frd-1");
        using var slvEditor = factory.CreateClientAs("editor-slv-1");
        using var slvReviewer = factory.CreateClientAs("reviewer-slv-1");

        // Freedonia editor creates, uploads, and submits a Freedonia submission.
        var frdSub = await factory.CreateSubmissionAsync(frdEditor, "FRD", "Freedonia Confidential Memo");
        (await TestApiFactory.UploadDocumentAsync(frdEditor, frdSub.Id, "memo.txt", "Freedonia only")).EnsureSuccessStatusCode();
        (await frdEditor.PostAsJsonAsync(
            $"/api/submissions/{frdSub.Id}/decision/submit",
            new SubmitDecisionRequest { ReviewerId = "reviewer-frd-1" },
            TestApiFactory.JsonOptions)).EnsureSuccessStatusCode();

        // Sylvania editor's submission list should be empty (Freedonia submission is hidden).
        var slvList = await slvEditor.GetFromJsonAsync<List<SubmissionSummaryDto>>("/api/submissions", TestApiFactory.JsonOptions);
        Assert.NotNull(slvList);
        Assert.Empty(slvList!);

        // Every direct attempt by Sylvania users to access Freedonia resources is blocked with 403 Forbidden.
        Assert.Equal(HttpStatusCode.Forbidden, (await slvEditor.GetAsync($"/api/submissions/{frdSub.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await slvEditor.GetAsync($"/api/submissions/{frdSub.Id}/snapshots")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await slvEditor.GetAsync($"/api/submissions/{frdSub.Id}/snapshots/1/download")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await slvEditor.GetAsync($"/api/submissions/{frdSub.Id}/audit")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await slvEditor.GetAsync("/api/submissions?countryCode=FRD")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await slvEditor.GetAsync("/api/countries/FRD/reviewers")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await slvEditor.GetAsync("/api/countries/FRD/recipients")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await slvReviewer.PostAsJsonAsync(
            $"/api/submissions/{frdSub.Id}/decision/approve",
            new ApproveDecisionRequest(),
            TestApiFactory.JsonOptions)).StatusCode);
    }

    /// <summary>
    /// Checks validation when selecting a reviewer or distribution recipient (422 Unprocessable Entity):
    /// - Cannot assign an Editor as the reviewer.
    /// - Cannot assign a Reviewer from another country.
    /// - Cannot select a distribution recipient from another country.
    /// </summary>
    [Fact]
    public async Task IneligibleReviewerOrCrossCountryRecipient_Returns422()
    {
        using var factory = new TestApiFactory();
        using var editor = factory.CreateClientAs("editor-frd-1");
        using var reviewer = factory.CreateClientAs("reviewer-frd-1");

        var submission = await factory.CreateSubmissionAsync(editor, "FRD", "Eligibility Validation");
        (await TestApiFactory.UploadDocumentAsync(editor, submission.Id, "doc.txt", "body")).EnsureSuccessStatusCode();

        // Trying to assign editor-frd-2 (who is an Editor, not a Reviewer) -> rejected (422).
        var assignEditor = await editor.PostAsJsonAsync(
            $"/api/submissions/{submission.Id}/decision/submit",
            new SubmitDecisionRequest { ReviewerId = "editor-frd-2" },
            TestApiFactory.JsonOptions);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, assignEditor.StatusCode);

        // Trying to assign reviewer-slv-1 (who is a Reviewer for Sylvania, not Freedonia) -> rejected (422).
        var assignForeignReviewer = await editor.PostAsJsonAsync(
            $"/api/submissions/{submission.Id}/decision/submit",
            new SubmitDecisionRequest { ReviewerId = "reviewer-slv-1" },
            TestApiFactory.JsonOptions);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, assignForeignReviewer.StatusCode);

        // Now submit to an eligible Freedonia reviewer and approve it so we can test Step 2 recipient validation.
        (await editor.PostAsJsonAsync(
            $"/api/submissions/{submission.Id}/decision/submit",
            new SubmitDecisionRequest { ReviewerId = "reviewer-frd-1" },
            TestApiFactory.JsonOptions)).EnsureSuccessStatusCode();
        (await reviewer.PostAsJsonAsync(
            $"/api/submissions/{submission.Id}/decision/approve",
            new ApproveDecisionRequest(),
            TestApiFactory.JsonOptions)).EnsureSuccessStatusCode();

        // Trying to distribute a Freedonia submission to a Sylvania recipient -> rejected (422).
        var crossCountryRecipient = await editor.PostAsJsonAsync(
            $"/api/submissions/{submission.Id}/distribution/complete",
            new CompleteDistributionRequest { RecipientId = "rcp-slv-treasury" },
            TestApiFactory.JsonOptions);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, crossCountryRecipient.StatusCode);
    }
}
