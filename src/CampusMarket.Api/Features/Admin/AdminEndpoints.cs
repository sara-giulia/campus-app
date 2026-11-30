using CampusMarket.Api.Features.Admin.PriceAccuracy;
using CampusMarket.Api.Features.Admin.PriceFeedback;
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

        // Admins only: /api/v1/admin/audit-log (read-only)
        var auditLog = app.MapGroup("/admin/audit-log");
        GetAuditLogEndpoint.Map(auditLog);

        return app;
    }
}
