namespace CampusMarket.Api.Common.Push;

// What the service worker shows (frontend/public/sw.js); Url is a path of the web app.
public sealed record PushPayload(string Title, string Body, string Url);
