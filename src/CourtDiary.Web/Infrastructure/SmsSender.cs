using System.Collections.Concurrent;
using CourtDiary.Web.Forms;

namespace CourtDiary.Web.Infrastructure;

// Sends the sign-in code by SMS.
// Right now no SMS provider is connected: in Development the code is written to the log and shown on
// the verify page. For production, put the call to your DLT-registered SMS provider in SendOtpAsync.
public class SmsSender
{
    private static readonly ConcurrentDictionary<string, string> LastCodes = new();

    private readonly ILogger<SmsSender> _log;
    private readonly IHostEnvironment _env;

    public SmsSender(ILogger<SmsSender> log, IHostEnvironment env)
    {
        _log = log;
        _env = env;
    }

    public Task SendOtpAsync(string mobile, string code, CancellationToken ct)
    {
        if (_env.IsDevelopment())
        {
            LastCodes[mobile] = code;
            _log.LogWarning("DEV SMS to {Mobile}: Court Diary code {Code}", PhoneRules.Mask(mobile), code);
        }
        else
        {
            _log.LogError("No SMS provider is set up. The code for {Mobile} was not sent.", PhoneRules.Mask(mobile));
        }
        return Task.CompletedTask;
    }

    // Development only: the verify page shows the last code.
    public static string? Peek(string mobile)
    {
        return LastCodes.TryGetValue(mobile, out var code) ? code : null;
    }
}
