import { screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { renderPage, t } from '../test/render'
import { LanguageSwitch } from './LanguageSwitch'
import { getLanguage } from './store'

describe('LanguageSwitch', () => {
  it('when rendered then shows the RO and EN options with the group label', () => {
    renderPage(<LanguageSwitch />)

    const group = screen.getByRole('group', { name: t('language.label') })
    expect(group).toBeVisible()
    expect(screen.getByRole('button', { name: 'RO' })).toBeVisible()
    expect(screen.getByRole('button', { name: 'EN' })).toBeVisible()
  })

  it('given Romanian is active when rendered then marks RO as pressed and EN as not pressed', () => {
    renderPage(<LanguageSwitch />, { language: 'ro' })

    expect(screen.getByRole('button', { name: 'RO' })).toHaveAttribute('aria-pressed', 'true')
    expect(screen.getByRole('button', { name: 'EN' })).toHaveAttribute('aria-pressed', 'false')
  })

  it('given English is active when rendered then marks EN as pressed', () => {
    renderPage(<LanguageSwitch />, { language: 'en' })

    expect(screen.getByRole('button', { name: 'EN' })).toHaveAttribute('aria-pressed', 'true')
  })

  it('when the user clicks EN then switches the language to en', async () => {
    const { user } = renderPage(<LanguageSwitch />, { language: 'ro' })

    await user.click(screen.getByRole('button', { name: 'EN' }))

    expect(getLanguage()).toBe('en')
  })
})
