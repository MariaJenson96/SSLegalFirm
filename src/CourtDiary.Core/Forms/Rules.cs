using System.Text.RegularExpressions;

namespace CourtDiary.Core.Forms;

public static partial class DateRules
{
    /// <summary>The next date must be after the hearing date (error 50001 in the database).</summary>
    public static string? NextDateError(DateOnly hearingDate, DateOnly? nextDate) =>
        nextDate is null ? "Choose the next date."
        : nextDate <= hearingDate ? "Next date must be after the hearing date."
        : null;

    /// <summary>Courts do not sit on Sundays: a warning, never a block.</summary>
    public static string? SundayWarning(DateOnly? date) =>
        date?.DayOfWeek == DayOfWeek.Sunday ? $"{date:dd MMM yyyy} is a Sunday. Check the date." : null;
}

public static partial class PhoneRules
{
    /// <summary>Normalises an Indian mobile number to 10 digits (drops +91, 0 and spaces).</summary>
    public static string? NormaliseMobile(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return null;
        var digits = new string(input.Where(char.IsAsciiDigit).ToArray());
        if (digits.Length == 12 && digits.StartsWith("91")) digits = digits[2..];
        else if (digits.Length == 11 && digits.StartsWith('0')) digits = digits[1..];
        return IndianMobile().IsMatch(digits) ? digits : null;
    }

    public static bool IsPhone(string value) => AnyPhone().IsMatch(value.Trim());

    /// <summary>Masks a number for logs: ******3210.</summary>
    public static string Mask(string mobile) => mobile.Length <= 4 ? "****" : new string('*', mobile.Length - 4) + mobile[^4..];

    [GeneratedRegex("^[6-9][0-9]{9}$")] private static partial Regex IndianMobile();
    [GeneratedRegex(@"^\+?[0-9 \-]{6,15}$")] private static partial Regex AnyPhone();
}
