namespace CourtDiary.Core.Models;

// Thrown when a stored procedure raises one of our errors (THROW 50001 and up).
// The message is written for the user, so pages can show it as it is.
public class BusinessRuleException : Exception
{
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

    public int Number { get; }

    public BusinessRuleException(int number, string message) : base(message)
    {
        Number = number;
    }
}

// Thrown when an update finds a different RowVersion (the row was saved somewhere else first).
public class ConcurrencyException : Exception
{
    public ConcurrencyException() : base("Changed in another tab, reload to continue.")
    {
    }

    public ConcurrencyException(string message) : base(message)
    {
    }
}
