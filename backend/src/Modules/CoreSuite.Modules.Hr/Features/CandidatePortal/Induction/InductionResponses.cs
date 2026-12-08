using System.Text.Json.Serialization;

namespace CoreSuite.Modules.Hr.Features.CandidatePortal.Induction;

/// <summary>One quiz question as the candidate sees it. The correct option is never part of it.</summary>
/// <param name="Text">The question.</param>
/// <param name="Options">The answer options in stored order; an answer is the index into this list.</param>
public sealed record InductionQuestion(string Text, IReadOnlyList<string> Options);

/// <summary>One H&amp;S document version the candidate is locked to, and where they are with it.</summary>
/// <param name="VersionId">The locked version; the id the other induction endpoints take.</param>
/// <param name="Title">The document's title.</param>
/// <param name="Version">The version number.</param>
/// <param name="HasQuiz"><c>false</c> for a version published before quizzes: the candidate confirms reading it instead.</param>
/// <param name="Questions">The quiz questions in stored order; empty without a quiz.</param>
/// <param name="Completed">Whether the version is completed (quiz passed or read confirmed); completed is final.</param>
/// <param name="CompletedAt">When it was completed (UTC); <c>null</c> until then.</param>
/// <param name="Attempts">Quiz attempts so far.</param>
public sealed record InductionItem(
    Guid VersionId,
    string Title,
    int Version,
    bool HasQuiz,
    IReadOnlyList<InductionQuestion> Questions,
    bool Completed,
    DateTimeOffset? CompletedAt,
    int Attempts);

/// <summary>Step 3 of the portal: every locked version in title order. With no locked versions <c>Items</c> is empty and <c>AllCompleted</c> is <c>true</c>.</summary>
/// <param name="Items">The locked versions, ordered by title.</param>
/// <param name="AllCompleted">Whether the declaration may be signed.</param>
public sealed record InductionResponse(IReadOnlyList<InductionItem> Items, bool AllCompleted);

/// <summary>A quiz answer: one chosen option index per question, in question order.</summary>
/// <param name="Answers">Exactly one option index per question, each within that question's options.</param>
public sealed record SubmitQuizRequest([property: JsonRequired] IReadOnlyList<int> Answers);

/// <summary>The server's score of a quiz answer. Never says which option is correct.</summary>
/// <param name="Passed"><c>true</c> when every answer was right; the version is then completed.</param>
/// <param name="CorrectCount">How many answers were right.</param>
/// <param name="QuestionCount">How many questions the quiz has.</param>
/// <param name="WrongQuestionNumbers">The numbers (from 1) of the questions answered wrongly; empty when passed.</param>
/// <param name="Attempts">Attempts so far, this one included; an answer to an already completed version changes nothing.</param>
public sealed record QuizResultResponse(
    bool Passed, int CorrectCount, int QuestionCount, IReadOnlyList<int> WrongQuestionNumbers, int Attempts);

/// <summary>
/// The candidate's declaration and signature on the H&amp;S induction. Exactly one of <see cref="DrawnSignaturePng"/> and
/// <see cref="TypedSignature"/> is given, as for the agreement.
/// </summary>
/// <param name="DeclarationAccepted">The ticked declaration; <c>false</c> is refused.</param>
/// <param name="DrawnSignaturePng">The drawn signature as a base64 PNG (at most 1 MB request); <c>null</c> when typed.</param>
/// <param name="TypedSignature">The typed signature; it must equal the candidate's legal name (ignoring case and extra spaces); <c>null</c> when drawn.</param>
public sealed record SignInductionRequest(
    [property: JsonRequired] bool DeclarationAccepted, string? DrawnSignaturePng, string? TypedSignature);

/// <summary>The declaration was signed; the candidate is now <c>ReadyForActivation</c>.</summary>
/// <param name="SignedAt">When the declaration was signed (UTC).</param>
public sealed record SignInductionResponse(DateTimeOffset SignedAt);
