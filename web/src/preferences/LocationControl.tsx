import { useState } from 'react'

export type Coordinates = {
  lat: number
  lng: number
}

type LocationControlProps = {
  theaters: { id: number; name: string }[]
  // null means "near me": any theater within the radius.
  homeTheaterId: number | null
  onHomeTheaterIdChange: (id: number | null) => void
  radiusMiles: number
  onRadiusMilesChange: (miles: number) => void
  coordinates: Coordinates | null
  onCoordinatesChange: (coordinates: Coordinates) => void
}

type LookupStatus = 'idle' | 'locating' | 'denied' | 'failed'

export function LocationControl({
  theaters,
  homeTheaterId,
  onHomeTheaterIdChange,
  radiusMiles,
  onRadiusMilesChange,
  coordinates,
  onCoordinatesChange,
}: LocationControlProps) {
  const [status, setStatus] = useState<LookupStatus>('idle')
  const isNearMe = homeTheaterId === null

  // Runs only on a click, so the browser's permission prompt never appears out of nowhere.
  function locate() {
    setStatus('locating')
    navigator.geolocation.getCurrentPosition(
      position => {
        onCoordinatesChange({ lat: position.coords.latitude, lng: position.coords.longitude })
        setStatus('idle')
      },
      error => setStatus(error.code === error.PERMISSION_DENIED ? 'denied' : 'failed'),
      { timeout: 10_000 },
    )
  }

  function statusMessage() {
    switch (status) {
      case 'locating': return 'Finding you…'
      case 'denied': return 'Location is blocked for this site. Allow it in the browser, or pick a theater.'
      case 'failed': return "Couldn't find your location. Try again, or pick a theater."
      case 'idle': return coordinates ? 'Location found. It stays in this page and is never saved.' : ''
    }
  }

  return (
    <>
      <div className="choices">
        <label>
          <input type="radio" name="where" checked={isNearMe} onChange={() => onHomeTheaterIdChange(null)} />
          Near me
        </label>
        <label>
          <input
            type="radio"
            name="where"
            checked={!isNearMe}
            disabled={theaters.length === 0}
            onChange={() => onHomeTheaterIdChange(theaters[0].id)}
          />
          One theater
        </label>
      </div>

      {isNearMe ? (
        <>
          <button type="button" onClick={locate} disabled={status === 'locating'}>Use my location</button>
          <p className="hint" aria-live="polite">{statusMessage()}</p>
          <label>
            Within {radiusMiles} {radiusMiles === 1 ? 'mile' : 'miles'}
            <input
              type="range"
              min={1}
              max={50}
              value={radiusMiles}
              onChange={e => onRadiusMilesChange(Number(e.target.value))}
            />
          </label>
        </>
      ) : (
        <label>
          Theater
          <select value={homeTheaterId} onChange={e => onHomeTheaterIdChange(Number(e.target.value))}>
            {theaters.map(theater => <option key={theater.id} value={theater.id}>{theater.name}</option>)}
          </select>
        </label>
      )}
    </>
  )
}
