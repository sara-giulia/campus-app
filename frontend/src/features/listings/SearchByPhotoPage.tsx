import { Link } from 'react-router'
import { useT } from '../../i18n/LanguageContext'
import { SearchByPhotoDropzone } from './SearchByPhotoDropzone'
import { SearchByPhotoResults } from './SearchByPhotoResults'
import { useSearchByPhoto } from './useSearchByPhoto'
import './browse.css'
import './searchByPhoto.css'

// Search by photo: upload any image and get the listings whose photos look most like it. The image is
// sent to POST /listings/search/photo (multipart, "file"), which runs CLIP on the server and ranks the
// stored photo vectors by cosine distance. No login needed; the file is only looked at, never saved.
export function SearchByPhotoPage() {
  const t = useT()
  const { state, upload, reset } = useSearchByPhoto()

  return (
    <div className="browse search-photo">
      <section className="browse__hero" aria-labelledby="search-photo-title">
        <div className="browse__hero-text">
          <p className="browse__hero-eyebrow">{t('searchByPhoto.eyebrow')}</p>
          <h1 id="search-photo-title" className="browse__hero-title">
            {t('searchByPhoto.title')}
          </h1>
          <p className="browse__hero-lead">{t('searchByPhoto.lead')}</p>
          <p className="browse__hero-lead search-photo__back">
            <Link to="/listings">{t('searchByPhoto.backToText')}</Link>
          </p>
        </div>
      </section>

      <div className="search-photo__layout">
        <SearchByPhotoDropzone state={state} onUpload={upload} onReset={reset} />
        <div className="search-photo__results">
          <SearchByPhotoResults state={state} />
        </div>
      </div>
    </div>
  )
}
