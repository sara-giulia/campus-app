import { render, screen, fireEvent } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { Avatar } from './Avatar'

describe('Avatar', () => {
  it('given no url when rendered then shows the initials', () => {
    render(<Avatar url={null} initials="AB" className="avatar--sm" />)
    expect(screen.getByText('AB')).toBeInTheDocument()
  })

  it('given a url when rendered then shows the thumbnail image', () => {
    render(<Avatar url="/avatars/u1.png" initials="AB" className="avatar--sm" />)
    const img = document.querySelector('img.avatar-img') as HTMLImageElement
    expect(img).not.toBeNull()
    expect(img.src).toContain('/avatars/u1.png/thumbnail')
  })

  it('given the image fails to load when the error fires then falls back to initials', () => {
    render(<Avatar url="/avatars/u1.png" initials="AB" className="avatar--sm" />)
    const img = document.querySelector('img.avatar-img') as HTMLImageElement
    fireEvent.error(img)
    expect(screen.getByText('AB')).toBeInTheDocument()
  })
})
