import { translate } from '../../i18n/store'
import type { PickupPointKind } from './types'

export function kindLabel(kind: PickupPointKind): string {
  return translate(`pickupPoints.kind.${kind}` as const)
}
