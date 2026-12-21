import { screen } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { renderPage, t } from '../../test/render'
import { ThemeToggle } from './ThemeToggle'

describe('ThemeToggle', () => {
  beforeEach(() => {
    document.documentElement.dataset.theme = 'light'
  })

  afterEach(() => {
    delete document.documentElement.dataset.theme
  })

  it('given the light theme when rendered then shows the switch to dark label', () => {
    renderPage(<ThemeToggle />)

    expect(screen.getByRole('button', { name: t('theme.dark') })).toBeVisible()
  })

  it('given the dark theme when rendered then shows the switch to light label', () => {
    document.documentElement.dataset.theme = 'dark'

    renderPage(<ThemeToggle />)

    expect(screen.getByRole('button', { name: t('theme.light') })).toBeVisible()
  })

  it('given the light theme when the user clicks the toggle then switches the document to dark and stores the choice', async () => {
    const { user } = renderPage(<ThemeToggle />)

    await user.click(screen.getByRole('button', { name: t('theme.dark') }))

    expect(document.documentElement.dataset.theme).toBe('dark')
    expect(localStorage.getItem('campusmarket.theme')).toBe('dark')
    expect(screen.getByRole('button', { name: t('theme.light') })).toBeVisible()
  })

  it('given the dark theme when the user clicks the toggle then switches the document to light and stores the choice', async () => {
    document.documentElement.dataset.theme = 'dark'
    const { user } = renderPage(<ThemeToggle />)

    await user.click(screen.getByRole('button', { name: t('theme.light') }))

    expect(document.documentElement.dataset.theme).toBe('light')
    expect(localStorage.getItem('campusmarket.theme')).toBe('light')
    expect(screen.getByRole('button', { name: t('theme.dark') })).toBeVisible()
  })
})
