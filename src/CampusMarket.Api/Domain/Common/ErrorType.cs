namespace CampusMarket.Api.Domain.Common;

public enum ErrorType
{
    Validation,
    NotFound,
    Conflict,
    Forbidden,
    // An outside service the request needs (the translator) is not configured or did not answer: HTTP 503.
    Unavailable
}
