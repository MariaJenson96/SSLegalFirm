using System.Globalization;
using System.Security.Claims;
using CourtDiary.Core.Models;
using CourtDiary.Web.Infrastructure;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;

namespace CourtDiary.Web.Components.Shared;

/// <summary>
/// Base for signed-in pages: resolves the UserId from the auth state (never from the URL), gives each page a
/// CancellationToken that is cancelled when the user leaves, and turns business errors into toasts.
/// </summary>
public abstract class AppComponentBase : ComponentBase, IDisposable
{
    private readonly CancellationTokenSource _cts = new();

    [CascadingParameter] private Task<AuthenticationState> AuthState { get; set; } = default!;
    [Inject] protected ToastService Toasts { get; set; } = default!;
    [Inject] protected NavigationManager Nav { get; set; } = default!;
    [Inject] protected IClock Clock { get; set; } = default!;

    protected CancellationToken Ct => _cts.Token;
    protected Guid UserId { get; private set; }
    protected ClaimsPrincipal User { get; private set; } = new();
    protected DateOnly Today => Clock.TodayIst;
    protected bool IsAdmin => User.IsInRole(CdClaims.AdminRole);

    protected override async Task OnInitializedAsync()
    {
        User = (await AuthState).User;
        UserId = User.UserId();
        await OnUserReadyAsync();
    }

    protected virtual Task OnUserReadyAsync() => Task.CompletedTask;

    /// <summary>Runs an action; business-rule and concurrency errors become an error toast.</summary>
    protected async Task<bool> TryAsync(Func<Task> action, string? successMessage = null)
    {
        try
        {
            await action();
            if (successMessage is not null) Toasts.Success(successMessage);
            return true;
        }
        catch (BusinessRuleException ex) { Toasts.Error(ex.Message); }
        catch (ConcurrencyException ex) { Toasts.Error(ex.Message); }
        catch (OperationCanceledException) when (Ct.IsCancellationRequested) { }
        return false;
    }

    protected static string Fmt(DateOnly? d) => d?.ToString("dd MMM yyyy", CultureInfo.InvariantCulture) ?? "—";
    protected static string FmtLong(DateOnly d) => d.ToString("dddd, dd MMMM yyyy", CultureInfo.InvariantCulture);

    public virtual void Dispose()
    {
        _cts.Cancel();
        _cts.Dispose();
        GC.SuppressFinalize(this);
    }
}
