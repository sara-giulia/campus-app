import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { renderPage, t } from '../../test/render'
import { PickupLocationModeToggle } from './PickupLocationModeToggle'
import type { PickupLocationMode } from './usePickupLocation'

function renderToggle(mode: PickupLocationMode, onChange = vi.fn()) {
  return { ...renderPage(<PickupLocationModeToggle mode={mode} onChange={onChange} />), onChange }
}

describe('PickupLocationModeToggle', () => {
  it('given the none mode when it renders then its radio is the one checked', () => {
    renderToggle('none')

    expect(screen.getByRole('radio', { name: t('customPickup.toggleNone') })).toBeChecked()
    expect(screen.getByRole('radio', { name: t('customPickup.toggleOfficial') })).not.toBeChecked()
    expect(screen.getByRole('radio', { name: t('customPickup.toggleCustom') })).not.toBeChecked()
  })

  it('given the none mode when the seller picks official then reports it', async () => {
    const { user, onChange } = renderToggle('none')

    await user.click(screen.getByRole('radio', { name: t('customPickup.toggleOfficial') }))

    expect(onChange).toHaveBeenCalledWith('official')
  })

  it('given the official mode when the seller picks custom then reports it', async () => {
    const { user, onChange } = renderToggle('official')

    await user.click(screen.getByRole('radio', { name: t('customPickup.toggleCustom') }))

    expect(onChange).toHaveBeenCalledWith('custom')
  })

  it('given the custom mode when the seller picks none then reports it', async () => {
    const { user, onChange } = renderToggle('custom')

    await user.click(screen.getByRole('radio', { name: t('customPickup.toggleNone') }))

    expect(onChange).toHaveBeenCalledWith('none')
  })
})
