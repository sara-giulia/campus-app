namespace CampusMarket.Api.Common.Push;

public enum PushSendResult
{
    Sent,
    // The push service answered 404 or 410: the subscription will never work again.
    Gone,
    Failed
}
