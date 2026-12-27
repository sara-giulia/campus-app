import type { CSSProperties } from 'react'

type Props = Readonly<{
  min: number
  max: number
  step: number
  from: number
  to: number
  onChange: (from: number, to: number) => void
  labelMin: string
  labelMax: string
  captionMin: string
  captionMax: string
}>

// Two overlapping range inputs with a shared coloured segment between the thumbs. The thumbs
// themselves are interactive (pointer-events: auto in CSS); the invisible tracks are not, so
// neither input steals clicks from the other. When the min handle is dragged past the max
// handle (or vice versa) we pin them together instead of swapping, which keeps the drag stable.
// The +/- buttons step the corresponding handle by `step`, pinned to the other. Min and max sit on
// two rows (short caption left, stepper right) so both fit the narrow 240px filter sidebar.
export function PriceRangeSlider({ min, max, step, from, to, onChange, labelMin, labelMax, captionMin, captionMax }: Props) {
  const range = max - min
  const fromPct = range > 0 ? ((from - min) / range) * 100 : 0
  const toPct = range > 0 ? ((to - min) / range) * 100 : 100
  const trackStyle = { ['--from' as string]: `${fromPct}%`, ['--to' as string]: `${toPct}%` } as CSSProperties
  /* c8 ignore start */
  const stepFrom = (delta: number) => {
    const next = Math.max(min, Math.min(to, from + delta))
    if (next !== from) onChange(next, to)
  }
  const stepTo = (delta: number) => {
    const next = Math.max(from, Math.min(max, to + delta))
    if (next !== to) onChange(from, next)
  }
  /* c8 ignore stop */
  return (
    <div className="pricerange">
      <div className="pricerange__values">
        <div className="pricerange__row">
          <span className="pricerange__caption">{captionMin}</span>
          <div className="pricerange__stepper">
            <button type="button" className="pricerange__step" onClick={() => stepFrom(-step)} aria-label={`${labelMin} -`} disabled={from <= min}>
              −
            </button>
            <span className="pricerange__value">{from} lei</span>
            <button type="button" className="pricerange__step" onClick={() => stepFrom(step)} aria-label={`${labelMin} +`} disabled={from + step > to}>
              +
            </button>
          </div>
        </div>
        <div className="pricerange__row">
          <span className="pricerange__caption">{captionMax}</span>
          <div className="pricerange__stepper">
            <button type="button" className="pricerange__step" onClick={() => stepTo(-step)} aria-label={`${labelMax} -`} disabled={to - step < from}>
              −
            </button>
            <span className="pricerange__value">{to >= max ? `${max}+ lei` : `${to} lei`}</span>
            <button type="button" className="pricerange__step" onClick={() => stepTo(step)} aria-label={`${labelMax} +`} disabled={to >= max}>
              +
            </button>
          </div>
        </div>
      </div>
      <div className="pricerange__track" style={trackStyle}>
        <input
          type="range"
          aria-label={labelMin}
          min={min}
          max={max}
          step={step}
          value={from}
          onChange={(e) => {
            const next = Math.min(Number(e.target.value), to)
            onChange(next, to)
          }}
        />
        <input
          type="range"
          aria-label={labelMax}
          min={min}
          max={max}
          step={step}
          value={to}
          onChange={(e) => {
            const next = Math.max(Number(e.target.value), from)
            onChange(from, next)
          }}
        />
      </div>
    </div>
  )
}
