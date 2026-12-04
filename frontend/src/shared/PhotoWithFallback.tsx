import { useState, type ImgHTMLAttributes, type ReactNode } from 'react'

type Props = Omit<ImgHTMLAttributes<HTMLImageElement>, 'src' | 'onError'> & {
  src: string
  // What is shown instead when the photo cannot be loaded (usually the category illustration).
  fallback: ReactNode
}

// A listing photo that turns into its fallback when it fails to load (deleted file, server error,
// offline), instead of the browser's broken-image icon. A new src is tried again.
export function PhotoWithFallback({ src, fallback, alt = '', ...rest }: Props) {
  const [failedSrc, setFailedSrc] = useState<string | null>(null)
  if (failedSrc === src) return <>{fallback}</>
  return <img {...rest} src={src} alt={alt} onError={() => setFailedSrc(src)} />
}
