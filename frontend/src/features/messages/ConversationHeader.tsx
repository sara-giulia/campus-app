import { Link } from 'react-router'
import { Avatar } from '../../app/ui'
import { useT } from '../../i18n/LanguageContext'
import { BlockButton } from '../blocks/BlockButton'
import { ReportMemberButton } from '../member-reports/ReportMemberButton'
import type { ConversationDetail } from './types'

type Props = {
  conversation: ConversationDetail
  otherId: string
  otherName: string
  otherAvatar: string | null
}

// The chat's header row: the other member's avatar and name, the listing title + price line,
// a direct link to the listing, and the block / report actions on that member.
export function ConversationHeader({ conversation, otherId, otherName, otherAvatar }: Props) {
  const t = useT()
  const priceLabel = conversation.listingPrice !== null ? `${conversation.listingPrice} lei` : null
  const headerLine = priceLabel ? `${conversation.listingTitle} - ${priceLabel}` : conversation.listingTitle

  return (
    <div className="chat__head">
      <div className="chat__peer">
        <Avatar url={otherAvatar} initials={otherName.slice(0, 1).toUpperCase()} className="chat__avatar" />
        <div className="chat__peer-text">
          <h1 className="chat__title">{otherName}</h1>
          <span className="chat__listing">{headerLine}</span>
        </div>
      </div>
      <div className="chat__header-actions">
        <Link to={`/listings/${conversation.listingId}`} className="chat__view-listing">
          {t('messages.viewListing')}
        </Link>
        <div className="chat__actions">
          <BlockButton memberId={otherId} name={otherName} />
          <ReportMemberButton memberId={otherId} name={otherName} conversationId={conversation.id} />
        </div>
      </div>
    </div>
  )
}
