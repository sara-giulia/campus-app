// Splits the remaining seconds into hours, minutes and seconds for the pickup QR countdown. The pickup
// token never spans a day, so hours is enough — no days component.
export function splitHms(totalSeconds: number): { hours: number; minutes: number; seconds: number } {
  const hours = Math.floor(totalSeconds / 3600)
  const minutes = Math.floor((totalSeconds % 3600) / 60)
  const seconds = totalSeconds % 60
  return { hours, minutes, seconds }
}
