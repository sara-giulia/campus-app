using CampusMarket.Api.Common.CQRS;

namespace CampusMarket.Api.Features.Payments.ListPayments;

// No filter or paging fields on purpose: payments are rare and the admin page only renders the
// full list. If the volume grows, paging is a drop-in extension.
public sealed record ListPaymentsQuery() : IQuery<ListPaymentsResponse>;
