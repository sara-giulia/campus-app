import { useState } from 'react'
import { API_URL } from '../../api/config'

// A member's picture inside the circle whose size and colours are given by className, or the initials when there is none
// (or it fails to load). url is the avatarUrl of the API; the small places use its thumbnail.
export function Avatar({ url, initials, className }: { url?: string | null; initials: string; className: string }) {
  const [failed, setFailed] = useState<string | null>(null)

  return (
    <span className={`avatar ${className}`} aria-hidden="true">
      {url && failed !== url ? (
        <img className="avatar-img" src={`${API_URL}${url}/thumbnail`} alt="" onError={() => setFailed(url)} />
      ) : (
        initials
      )}
    </span>
  )
}
