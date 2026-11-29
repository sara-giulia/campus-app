using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Domain.Payments;

namespace CampusMarket.Api.Features.Payments.ListPayments;

// Admin-only read of every payment attempt, newest first. The endpoint already enforces the Admin
// policy; the handler only shapes the response.
public sealed class ListPaymentsHandler(IPaymentRepository payments)
    : IQueryHandler<ListPaymentsQuery, ListPaymentsResponse>
{
    public async Task<Result<ListPaymentsResponse>> HandleAsync(
        ListPaymentsQuery query, CancellationToken ct)
    {
        var all = await payments.GetAllAsync(ct);
        var items = all.Select(ListPaymentsItem.From).ToList();
        return new ListPaymentsResponse(items, items.Count);
    }
}
