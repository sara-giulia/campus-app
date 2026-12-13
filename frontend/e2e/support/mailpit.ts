// Reads the emails the API sent to Mailpit (docker-compose.yml service "mailpit", HTTP API on port 8025).
// The API must run with Email__Host pointing at Mailpit (SmtpEmailSender); with the logger-only sender the
// email body is dropped and the 2FA code exists nowhere else (only its SHA-256 hash is stored in the database).
// The code is returned to the test and never logged or written to a file.

import { MAILPIT_URL } from './env.ts'

// Subject of the 2FA email (src/CampusMarket.Api/Features/Auth/TwoFactor/TwoFactorEmail.cs).
export const TWO_FACTOR_SUBJECT = 'Your CampusMarket sign-in code'

const CODE_PATTERN = /\b(\d{6})\b/

interface MailpitSummary {
  ID: string
  Created: string
  Subject: string
}

interface MailpitSearchResponse {
  messages: MailpitSummary[] | null
}

interface MailpitMessage {
  Text: string
}

export interface WaitForCodeOptions {
  // Only emails received at or after this moment count (take it right before the login click),
  // so a code from an earlier login or resend is never returned.
  since?: Date
  // Upper bound of the polling; the call fails with a clear message after it.
  timeoutMs?: number
  // Time between two polls.
  intervalMs?: number
}

async function mailpit(path: string, init?: RequestInit): Promise<Response> {
  let response: Response
  try {
    response = await fetch(`${MAILPIT_URL}${path}`, init)
  } catch (error) {
    throw new Error(
      `Mailpit is not reachable at ${MAILPIT_URL} (start it with "docker compose up -d mailpit", or set E2E_MAILPIT_URL).`,
      { cause: error },
    )
  }
  if (!response.ok) throw new Error(`Mailpit ${init?.method ?? 'GET'} ${path} answered ${response.status}.`)
  return response
}

function searchQuery(email: string, subject?: string): string {
  const parts = [`to:"${email}"`]
  if (subject) parts.push(`subject:"${subject}"`)
  return encodeURIComponent(parts.join(' '))
}

const delay = (ms: number) => new Promise((resolve) => setTimeout(resolve, ms))

// Polls Mailpit until the newest 2FA email for `email` (received after `since`) arrives,
// then returns the 6-digit code from its body.
export async function getLatestTwoFactorCode(email: string, options: WaitForCodeOptions = {}): Promise<string> {
  const { since, timeoutMs = 15_000, intervalMs = 250 } = options
  const deadline = Date.now() + timeoutMs

  while (Date.now() < deadline) {
    const response = await mailpit(`/api/v1/search?query=${searchQuery(email, TWO_FACTOR_SUBJECT)}&limit=10`)
    const { messages } = (await response.json()) as MailpitSearchResponse
    // Mailpit returns the newest message first.
    const latest = (messages ?? []).find((m) => !since || new Date(m.Created).getTime() >= since.getTime())
    if (latest) {
      const message = (await (await mailpit(`/api/v1/message/${latest.ID}`)).json()) as MailpitMessage
      const match = CODE_PATTERN.exec(message.Text)
      if (!match || !match[1]) throw new Error(`The 2FA email to ${email} has no 6-digit code.`)
      return match[1]
    }
    await delay(intervalMs)
  }
  throw new Error(`No 2FA email to ${email} arrived in Mailpit within ${timeoutMs} ms.`)
}

// Deletes every email sent to `email` (or only the ones with `subject`).
export async function deleteMessagesTo(email: string, subject?: string): Promise<void> {
  await mailpit(`/api/v1/search?query=${searchQuery(email, subject)}`, { method: 'DELETE' })
}

// Deletes every email in Mailpit. Only for a clean local run: tests use deleteMessagesTo with their own unique address.
export async function deleteAllMessages(): Promise<void> {
  await mailpit('/api/v1/messages', { method: 'DELETE' })
}
