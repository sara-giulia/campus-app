using CampusMarket.Api.Common.CQRS;

namespace CampusMarket.Api.Features.WeeklyDigest.SendWeeklyDigests;

// Sends the weekly digest to every member whose digest is due. Returns how many emails went out.
public sealed record SendWeeklyDigestsCommand : ICommand<int>;
