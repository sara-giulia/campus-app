import { useState } from 'react'
import { useNavigate } from 'react-router'
import { api } from '../../api/client'
import { errorMessage } from '../../app/errorMessage'
import { useT } from '../../i18n/LanguageContext'
import { offerErrorMessage } from '../offers/errors'
import { formatDateTime, type GetListingShareResponse, type ReserveListingResponse } from './publicTypes'
import type { ListingDetail } from './types'

type PromoteListingResponse = { sessionId: string; url: string }

// POST /listings/{id}/conversations returns the id of the conversation the message was sent to
// (started when there was none).
type MessageSent = { conversationId: string }

// POST /listings/{id}/offers: the offer lives in the buyer's conversation (started by the offer when there was none).
type OfferMade = { conversationId: string }

type Deps = {
  id: string
  favorite: boolean
  setListing: (listing: ListingDetail) => void
  setFavorite: (value: boolean) => void
}

// Everything the visitor clicks on a listing: toggle favorite, share the OG link, reserve, promote,
// make an offer, send a message to the seller, report the listing. The `busy` string tracks which
// action is in flight (one at a time, by name), so the matching button shows the spinner.
export function useListingPageActions({ id, favorite, setListing, setFavorite }: Deps) {
  const t = useT()
  const navigate = useNavigate()

  const [notice, setNotice] = useState<string | null>(null)
  const [actionError, setActionError] = useState<string | null>(null)
  const [busy, setBusy] = useState<string | null>(null)
  const [offerError, setOfferError] = useState<string | null>(null)

  async function run(name: string, action: () => Promise<void>) {
    setBusy(name)
    setActionError(null)
    setNotice(null)
    try {
      await action()
    } catch (err) {
      setActionError(errorMessage(err))
    } finally {
      setBusy(null)
    }
  }

  const toggleFavorite = () =>
    run('favorite', async () => {
      if (favorite) await api.delete(`/members/me/favorites/${id}`)
      else await api.post(`/members/me/favorites/${id}`)
      setFavorite(!favorite)
    })

  // Copies the server-rendered Open Graph URL (not the SPA URL) so WhatsApp, Facebook and Twitter
  // find og:title / og:image / og:description when they scrape the link. The OG page carries a
  // meta-refresh to the SPA, so a human who clicks the shared link still lands on /listings/{id}.
  const share = () =>
    run('share', async () => {
      const info = await api.get<GetListingShareResponse>(`/listings/${id}/share`, { auth: false })
      try {
        await navigator.clipboard.writeText(info.ogUrl)
        setNotice(t('listingPage.shareCopied'))
      } catch {
        setActionError(t('listingPage.shareFailed'))
      }
    })

  const reserve = () =>
    run('reserve', async () => {
      const reservation = await api.post<ReserveListingResponse>(`/listings/${id}/reservations`)
      setListing(await api.get<ListingDetail>(`/listings/${id}`))
      setNotice(t('listingPage.reserved', { date: formatDateTime(reservation.expiresAt) }))
    })

  // Starts the same Stripe Checkout flow as the "Promovează" button on /my/listings, so the seller
  // can pay from the listing page itself without first going back to their list.
  const promote = () =>
    run('promote', async () => {
      const response = await api.post<PromoteListingResponse>(`/listings/${id}/promote`)
      window.location.href = response.url
    })

  // Makes the offer and opens the conversation, where it appears among the messages.
  async function makeOffer(amount: number) {
    setOfferError(null)
    try {
      const made = await api.post<OfferMade>(`/listings/${id}/offers`, { amount })
      navigate(`/messages/${made.conversationId}`)
    } catch (err) {
      setOfferError(offerErrorMessage(err))
      throw err
    }
  }

  const sendMessage = (text: string) =>
    run('message', async () => {
      const sent = await api.post<MessageSent>(`/listings/${id}/conversations`, { text })
      navigate(`/messages/${sent.conversationId}`)
    })

  const report = (reason: string) =>
    run('report', async () => {
      await api.post(`/listings/${id}/reports`, { reason })
      setNotice(t('listingPage.reportThanks'))
    })

  return {
    busy,
    notice,
    setNotice,
    actionError,
    offerError,
    clearOfferError: () => setOfferError(null),
    toggleFavorite,
    share,
    reserve,
    promote,
    makeOffer,
    sendMessage,
    report,
  }
}
