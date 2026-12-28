import { useEffect, useState } from 'react'
import { api } from '../../api/client'
import { ApiError } from '../../api/errors'
import { Alert, Badge, Card, Loading, PageHeader, VerifiedBadge } from '../../app/ui'
import { formatDate } from '../../i18n/format'
import { BlockedMembersCard } from '../blocks/BlockedMembersCard'
import { SavedSearchesCard } from '../saved-searches/SavedSearchesCard'
import { WeeklyDigestCard } from '../weekly-digest/WeeklyDigestCard'
import { NotificationsCard } from './NotificationsCard'
import './profile.css'
import { AvatarCard } from './AvatarCard'
import { DetailsForm } from './DetailsForm'
import { TwoFactorCard } from './TwoFactorCard'
import { DangerZone } from './DangerZone'
import { useT } from '../../i18n/LanguageContext'
import { translate } from '../../i18n/store'

interface MyProfile {
  id: string
  name: string
  email: string
  role: 'Student' | 'Admin'
  createdAt: string
  twoFactorEnabled: boolean
  twoFactorRequired: boolean
  avatarUrl: string | null
  weeklyDigestEnabled: boolean
  // See Member.IsStudentVerified on the API: Admin or a university-domain email. Optional for old API
  // responses, and defaults to false when the field is missing.
  studentVerified?: boolean
}

function formatMemberDate(iso: string): string {
  const date = new Date(iso)
  return Number.isNaN(date.getTime()) ? iso : formatDate(date, { year: 'numeric', month: 'long', day: 'numeric' })
}

export function MyProfilePage() {
  const t = useT()
  const [profile, setProfile] = useState<MyProfile | null>(null)
  const [loadError, setLoadError] = useState<string | null>(null)
  const [loading, setLoading] = useState(true)

  useEffect(() => {
    const controller = new AbortController()
    api
      .get<MyProfile>('/members/me', { signal: controller.signal })
      .then((data) => setProfile(data))
      .catch((err: unknown) => {
        if (err instanceof DOMException && err.name === 'AbortError') return
        if (err instanceof ApiError) {
          setLoadError(err.code === 'Network.Unreachable' ? translate('common.networkUnreachable') : err.message)
        } else {
          setLoadError(translate('common.unexpectedError'))
        }
      })
      .finally(() => setLoading(false))
    return () => controller.abort()
  }, [])

  if (loading) return <Loading text={t('profile.loading')} />

  if (loadError || !profile) {
    return (
      <div className="profile">
        <PageHeader eyebrow={t('profile.eyebrow')} title={t('profile.title')} />
        <Alert tone="error">{loadError ?? t('profile.loadFailed')}</Alert>
      </div>
    )
  }

  const roleLabel = profile.role === 'Admin' ? t('profile.role.admin') : t('profile.role.student')

  return (
    <div className="profile">
      <PageHeader eyebrow={t('profile.eyebrow')} title={t('profile.title')} lead={t('profile.lead')} />

      <Card className="profile__card">
        <h2 className="profile__card-title">{t('profile.details.title')}</h2>
        <dl className="profile__details">
          <div>
            <dt>{t('profile.details.name')}</dt>
            <dd>{profile.name}</dd>
          </div>
          <div>
            <dt>{t('profile.details.email')}</dt>
            <dd>{profile.email}</dd>
          </div>
          <div>
            <dt>{t('profile.details.role')}</dt>
            <dd>
              <Badge tone={profile.role === 'Admin' ? 'accent' : 'neutral'}>{roleLabel}</Badge>
              {profile.studentVerified && (
                <>
                  {' '}
                  <VerifiedBadge size="md" />
                </>
              )}
            </dd>
          </div>
          <div>
            <dt>{t('profile.details.memberSince')}</dt>
            <dd>{formatMemberDate(profile.createdAt)}</dd>
          </div>
        </dl>
      </Card>

      <AvatarCard userId={profile.id} name={profile.name} avatarUrl={profile.avatarUrl} onChange={(avatarUrl) => setProfile((p) => p && { ...p, avatarUrl })} />

      <DetailsForm name={profile.name} onChange={(name) => setProfile((p) => p && { ...p, name })} />

      <DangerZone />

      <TwoFactorCard
        role={profile.role}
        enabled={profile.twoFactorEnabled}
        required={profile.twoFactorRequired}
        onToggled={(twoFactorEnabled, twoFactorRequired) => setProfile((p) => p && { ...p, twoFactorEnabled, twoFactorRequired })}
      />

      <NotificationsCard />

      <WeeklyDigestCard enabled={profile.weeklyDigestEnabled} onChange={(weeklyDigestEnabled) => setProfile((p) => p && { ...p, weeklyDigestEnabled })} />

      <SavedSearchesCard />

      <BlockedMembersCard />
    </div>
  )
}
