// The Admin seeded by the API in Development (src/CampusMarket.Api/appsettings.Development.json, Seed:*).
// The Admin always has 2FA. Its address is shared by every run, so use it only in a test about the Admin.
export const ADMIN_EMAIL = process.env.E2E_ADMIN_EMAIL ?? 'admin@campusmarket.ro'
export const ADMIN_PASSWORD = process.env.E2E_ADMIN_PASSWORD ?? 'Admin12345'
