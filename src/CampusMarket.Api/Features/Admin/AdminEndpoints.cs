using CampusMarket.Api.Features.Admin.Dashboard.GetDashboard;
using CampusMarket.Api.Features.Admin.ModelCatalog.GetMlModels;
using CampusMarket.Api.Features.Admin.ModelVersions.ActivateModelVersion;
using CampusMarket.Api.Features.Admin.ModelVersions.GetModelVersions;
using CampusMarket.Api.Features.Admin.PriceAccuracy;
using CampusMarket.Api.Features.Admin.PriceFeedback;
using CampusMarket.Api.Features.Admin.Retraining.GetRetrainingRun;
using CampusMarket.Api.Features.Admin.Retraining.GetRetrainingRuns;
using CampusMarket.Api.Features.Admin.Retraining.StartRetraining;
using CampusMarket.Api.Features.Admin.TrainingExamples;
using CampusMarket.Api.Features.AuditLog.GetAuditLog;

namespace CampusMarket.Api.Features.Admin;

public static class AdminEndpoints
{
    public static IEndpointRouteBuilder MapAdminEndpoints(this IEndpointRouteBuilder app)
    {
        // Admins only: /api/v1/admin/ml
        var ml = app.MapGroup("/admin/ml");
        PriceAccuracyEndpoint.Map(ml);
        PriceFeedbackEndpoint.Map(ml);
        TrainingExamplesEndpoint.Map(ml);
        GetModelVersionsEndpoint.Map(ml);
        ActivateModelVersionEndpoint.Map(ml);
        StartRetrainingEndpoint.Map(ml);
        GetRetrainingRunsEndpoint.Map(ml);
        GetRetrainingRunEndpoint.Map(ml);
        GetMlModelsEndpoint.Map(ml);

        // Admins only: /api/v1/admin/audit-log (read-only)
        var auditLog = app.MapGroup("/admin/audit-log");
        GetAuditLogEndpoint.Map(auditLog);

        // Admins only: /api/v1/admin/dashboard (read-only)
        var admin = app.MapGroup("/admin");
        GetDashboardEndpoint.Map(admin);

        return app;
    }
}
