import { api } from '../../api/client'
import type { HelpAskRequest, HelpAskResponse } from './types'

export function askHelp(request: HelpAskRequest, signal?: AbortSignal): Promise<HelpAskResponse> {
  return api.post<HelpAskResponse>('/help/ask', request, { signal })
}
