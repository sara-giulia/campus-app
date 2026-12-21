import { fireEvent, screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { renderPage } from '../test/render'
import { PhotoWithFallback } from './PhotoWithFallback'

describe('PhotoWithFallback', () => {
  it('given a src when rendered then shows the image', () => {
    renderPage(<PhotoWithFallback src="/photo.webp" alt="algebra" fallback={<span>fallback</span>} />)

    expect(screen.getByRole('img', { name: 'algebra' })).toHaveAttribute('src', '/photo.webp')
  })

  it('given the image fails when onError fires then shows the fallback', () => {
    renderPage(<PhotoWithFallback src="/missing.webp" alt="algebra" fallback={<span>fallback</span>} />)

    fireEvent.error(screen.getByRole('img', { name: 'algebra' }))

    expect(screen.getByText('fallback')).toBeVisible()
  })
})
