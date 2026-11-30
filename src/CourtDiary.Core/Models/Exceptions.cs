namespace CourtDiary.Core.Models;

/// <summary>A rule broken in a stored procedure (THROW 50001 and up), with a message safe to show.</summary>
public sealed class BusinessRuleException(int number, string message) : Exception(message)
{
    public int Number { get; } = number;
    public const int NextDateNotAfterHearing = 50001;
    public const int InvalidCase = 50002;
    public const int CourtProblem = 50003;
    public const int HearingNotFound = 50004;
    public const int CaseNotFound = 50005;
    public const int TaskProblem = 50006;
    public const int NoteNotFound = 50007;
    public const int NoteLength = 50008;
    public const int InvalidDate = 50009;
    public const int OtpRateLimited = 50010;
    public const int OtpLocked = 50011;
    public const int OtpWrong = 50012;
    public const int OtpExpired = 50013;
    public const int ConsentRequired = 50014;
    public const int AccountNotFound = 50015;
    public const int CaseClosed = 50016;
}

/// <summary>The row's RowVersion no longer matches: it was changed in another tab or device.</summary>
public sealed class ConcurrencyException(string message = "Changed in another tab, reload to continue.") : Exception(message);

public sealed class NotFoundException(string message) : Exception(message);
