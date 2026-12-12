import type { Category, Condition } from './types'

export interface PhotoMatchItem {
  id: string
  title: string
  category: Category
  condition: Condition
  price: number
  similarity: number
  coverPhotoId: string | null
}

export interface SearchByPhotoResponse {
  visualMatches: PhotoMatchItem[]
  titleMatches: PhotoMatchItem[]
}

export type SearchByPhotoState =
  | { status: 'idle' }
  | { status: 'loading'; previewUrl: string }
  | { status: 'done'; previewUrl: string; visualMatches: PhotoMatchItem[]; titleMatches: PhotoMatchItem[] }
  | { status: 'error'; previewUrl: string | null; message: string; unavailable: boolean }
