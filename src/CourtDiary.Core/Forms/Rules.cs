using System.Text.RegularExpressions;

namespace CourtDiary.Core.Forms;

public static class DateRules
{
    public static string? NextDateError(DateOnly hearingDate, DateOnly? nextDate)
    {
        if (nextDate == null)
            return "Choose the next date.";
        if (nextDate <= hearingDate)
            return "Next date must be after the hearing date.";
        return null;
    }

    // Courts do not sit on Sundays. We only warn, we do not block.
    public static string? SundayWarning(DateOnly? date)
    {
        if (date != null && date.Value.DayOfWeek == DayOfWeek.Sunday)
            return $"{date:dd MMM yyyy} is a Sunday. Check the date.";
        return null;
    }
}

public static class PhoneRules
{
    private static readonly Regex IndianMobile = new("^[6-9][0-9]{9}$");
    private static readonly Regex AnyPhone = new(@"^\+?[0-9 \-]{6,15}$");

    // Turns "+91 98765 43210" or "09876543210" into "9876543210". Returns null if it is not a valid mobile.
    public static string? NormaliseMobile(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return null;

        var digits = new string(input.Where(char.IsAsciiDigit).ToArray());
        if (digits.Length == 12 && digits.StartsWith("91"))
            digits = digits.Substring(2);
        else if (digits.Length == 11 && digits.StartsWith("0"))
            digits = digits.Substring(1);

        return IndianMobile.IsMatch(digits) ? digits : null;
    }

    public static bool IsPhone(string value)
    {
        return AnyPhone.IsMatch(value.Trim());
    }

    // For logs: 9876543210 -> ******3210
    public static string Mask(string mobile)
    {
        if (mobile.Length <= 4)
            return "****";
        return new string('*', mobile.Length - 4) + mobile.Substring(mobile.Length - 4);
    }
}
