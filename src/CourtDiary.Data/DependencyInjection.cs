using CourtDiary.Core.Abstractions;
using Microsoft.Extensions.DependencyInjection;

namespace CourtDiary.Data;

public static class DependencyInjection
{
    /// <summary>Repositories are stateless: each call opens and closes its own pooled connection.</summary>
    public static IServiceCollection AddCourtDiaryData(this IServiceCollection services)
    {
        services.AddSingleton<SqlConnectionFactory>();
        services.AddSingleton<IAuthRepository, AuthRepository>();
        services.AddSingleton<IUserRepository, UserRepository>();
        services.AddSingleton<ICourtRepository, CourtRepository>();
        services.AddSingleton<ICaseRepository, CaseRepository>();
        services.AddSingleton<IHearingRepository, HearingRepository>();
        services.AddSingleton<ITaskRepository, TaskRepository>();
        services.AddSingleton<INoteRepository, NoteRepository>();
        services.AddSingleton<INotificationRepository, NotificationRepository>();
        services.AddSingleton<IExportRepository, ExportRepository>();
        services.AddSingleton<IAdminRepository, AdminRepository>();
        services.AddSingleton<IMaintenanceRepository, MaintenanceRepository>();
        return services;
    }
}
