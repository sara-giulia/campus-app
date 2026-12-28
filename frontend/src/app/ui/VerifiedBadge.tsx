import { translate } from '../../i18n/store'
import { ShieldIcon } from './Icons'

// Small "Verificat" / "Verified" badge next to a member's name. Rendered wherever a Student-verified
// seller shows up — the member's own profile, a public profile, and the seller line on a listing card.
// Keeps the same size and tooltip everywhere so the signal reads the same way across the app.
export function VerifiedBadge({ size = 'sm' }: { size?: 'sm' | 'md' }) {
  const label = translate('profile.studentVerified.label')
  const tooltip = translate('profile.studentVerified.title')
  const iconSize = size === 'md' ? 16 : 12
  return (
    <span className={`verified-badge verified-badge--${size}`} title={tooltip} aria-label={tooltip}>
      <ShieldIcon size={iconSize} />
      <span>{label}</span>
    </span>
  )
}
