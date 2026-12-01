using System.Globalization;
using System.Security.Claims;
using CourtDiary.Web.Models;
using CourtDiary.Web.Infrastructure;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;

namespace CourtDiary.Web.Components.Shared;

// Base class for the signed-in pages.
// Gives every page the user id, a cancellation token for when the user leaves, and error toasts.
public abstract class AppComponentBase : ComponentBase, IDisposable
{
    private readonly CancellationTokenSource _cts = new CancellationTokenSource();
    private bool _disposed;

    [CascadingParameter] private Task<AuthenticationState> AuthState { get; set; } = default!;
    [Inject] protected ToastService Toasts { get; set; } = default!;
    [Inject] protected NavigationManager Nav { get; set; } = default!;

    protected CancellationToken Ct => _cts.Token;
    protected Guid UserId { get; private set; }
    protected ClaimsPrincipal User { get; private set; } = new ClaimsPrincipal();
    protected DateOnly Today => IndiaTime.Today();
    protected bool IsAdmin => User.IsInRole(CdClaims.AdminRole);

    // When the user leaves a page while it is still loading, its queries are cancelled.
    // That is expected, so do not show it as an error on the next page.
    public override async Task SetParametersAsync(ParameterView parameters)
    {
        try
        {
            await base.SetParametersAsync(parameters);
        }
        catch (Exception) when (_disposed)
        {
        }
    }

    protected override async Task OnInitializedAsync()
    {
        var state = await AuthState;
        User = state.User;
        UserId = User.UserId();
        await OnUserReadyAsync();
    }

    // Pages override this to load their data.
    protected virtual Task OnUserReadyAsync()
    {
        return Task.CompletedTask;
    }

    // Runs a save/delete action. If the database rejects it, show the message as a toast.
    protected async Task<bool> TryAsync(Func<Task> action, string? successMessage = null)
    {
        try
        {
            await action();
            if (successMessage != null)
                Toasts.Success(successMessage);
            return true;
        }
        catch (BusinessRuleException ex)
        {
            Toasts.Error(ex.Message);
        }
        catch (ConcurrencyException ex)
        {
            Toasts.Error(ex.Message);
        }
        catch (Exception) when (_disposed)
        {
            // The user left the page.
        }
        return false;
    }

    protected static string Fmt(DateOnly? date)
    {
        return date == null ? "—" : date.Value.ToString("dd MMM yyyy", CultureInfo.InvariantCulture);
    }

    protected static string FmtLong(DateOnly date)
    {
        return date.ToString("dddd, dd MMMM yyyy", CultureInfo.InvariantCulture);
    }

    public virtual void Dispose()
    {
        _disposed = true;
        _cts.Cancel();
        _cts.Dispose();
    }
}
