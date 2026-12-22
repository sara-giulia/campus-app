import { render } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import {
  AlertIcon,
  ArrowRightIcon,
  CheckIcon,
  CloseIcon,
  EyeIcon,
  EyeOffIcon,
  HandshakeIcon,
  LogoutIcon,
  MenuIcon,
  MoonIcon,
  ShieldIcon,
  SparkleIcon,
  SunIcon,
  TagIcon,
} from './Icons'

const icons = [
  ['SunIcon', SunIcon],
  ['MoonIcon', MoonIcon],
  ['MenuIcon', MenuIcon],
  ['CloseIcon', CloseIcon],
  ['EyeIcon', EyeIcon],
  ['EyeOffIcon', EyeOffIcon],
  ['AlertIcon', AlertIcon],
  ['CheckIcon', CheckIcon],
  ['ArrowRightIcon', ArrowRightIcon],
  ['LogoutIcon', LogoutIcon],
  ['SparkleIcon', SparkleIcon],
  ['ShieldIcon', ShieldIcon],
  ['TagIcon', TagIcon],
  ['HandshakeIcon', HandshakeIcon],
] as const

describe('Icons', () => {
  it.each(icons)('%s renders an svg of default size 20', (_name, Icon) => {
    const { container } = render(<Icon />)
    const svg = container.querySelector('svg')
    expect(svg).not.toBeNull()
    expect(svg?.getAttribute('width')).toBe('20')
  })

  it('given a custom size when rendered then overrides the default', () => {
    const { container } = render(<SunIcon size={32} />)
    expect(container.querySelector('svg')?.getAttribute('width')).toBe('32')
  })
})
