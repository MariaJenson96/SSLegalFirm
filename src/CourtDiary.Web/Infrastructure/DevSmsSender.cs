using System.Collections.Concurrent;
using CourtDiary.Core.Abstractions;
using CourtDiary.Core.Forms;

namespace CourtDiary.Web.Infrastructure;

// For development only: no SMS is sent. The code is written to the log and shown on the verify page.
// For production, add a class for your DLT-registered SMS provider that implements ISmsSender.
public class DevSmsSender : ISmsSender
{
    private static readonly ConcurrentDictionary<string, string> LastCodes = new();

    private readonly ILogger<DevSmsSender> _log;
    private readonly IHostEnvironment _env;

    public DevSmsSender(ILogger<DevSmsSender> log, IHostEnvironment env)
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

    public static string? Peek(string mobile)
    {
        return LastCodes.TryGetValue(mobile, out var code) ? code : null;
    }
}
