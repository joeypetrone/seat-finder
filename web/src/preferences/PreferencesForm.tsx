import { useEffect, useState } from 'react'
import type { SubmitEvent } from 'react'
import { readFieldErrors } from '../api/fieldErrors'
import type { FieldErrors } from '../api/fieldErrors'
import type { Preferences, Theater } from '../api/types'
import { FieldError } from './FieldError'
import { LocationControl } from './LocationControl'
import type { Coordinates } from './LocationControl'
import { ZonePicker } from './ZonePicker'
import './preferences.css'

const partySizes = [1, 2, 3, 4, 5, 6, 7, 8]

export function PreferencesForm() {
  const [theaters, setTheaters] = useState<Theater[]>([])
  // null until the saved preferences arrive.
  const [preferences, setPreferences] = useState<Preferences | null>(null)
  const [coordinates, setCoordinates] = useState<Coordinates | null>(null)
  const [errors, setErrors] = useState<FieldErrors>({})
  const [message, setMessage] = useState('')

  useEffect(() => {
    async function load() {
      try {
        const theatersResponse = await fetch('/theaters')
        if (!theatersResponse.ok) {
          setMessage("Couldn't load the theaters.")
          return
        }
        setTheaters(await theatersResponse.json())

        const preferencesResponse = await fetch('/preferences')
        if (!preferencesResponse.ok) {
          setMessage("Couldn't load the preferences.")
          return
        }
        setPreferences(await preferencesResponse.json())
      } catch {
        setMessage("Couldn't reach the API. Is it running?")
      }
    }
    load()
  }, [])

  // Changes only the fields passed in and keeps the rest.
  function update(changes: Partial<Preferences>) {
    setPreferences(current => current && { ...current, ...changes })
    setMessage('')
  }

  async function handleSubmit(event: SubmitEvent<HTMLFormElement>) {
    // Without this the browser reloads the page, its default for submitting a form.
    event.preventDefault()
    setErrors({})
    setMessage('Saving…')
    try {
      const response = await fetch('/preferences', {
        method: 'PUT',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(preferences),
      })

      if (response.ok) {
        setPreferences(await response.json())
        setMessage('Saved.')
      } else if (response.status === 400) {
        setErrors(await readFieldErrors(response))
        setMessage('Check the fields marked above.')
      } else {
        setMessage('Something went wrong. Nothing was saved.')
      }
    } catch {
      setMessage("Couldn't reach the API. Nothing was saved.")
    }
  }

  // The biggest room, so the map has every row and seat the API accepts.
  const largestRoom = theaters
    .flatMap(theater => theater.auditoriums)
    .toSorted((a, b) => b.rows.length * b.seatsPerRow - a.rows.length * a.seatsPerRow)
    .at(0)

  if (!preferences || !largestRoom) {
    return <p role="status">{message || 'Loading your preferences…'}</p>
  }

  return (
    <form className="preferences" onSubmit={handleSubmit}>
      <h2>Your preferences</h2>

      <fieldset>
        <legend>Party</legend>
        <label>
          Seats together
          <select value={preferences.partySize} onChange={e => update({ partySize: Number(e.target.value) })}>
            {partySizes.map(size => <option key={size}>{size}</option>)}
          </select>
        </label>
        <FieldError messages={errors.partySize} />
      </fieldset>

      <fieldset>
        <legend>Where do you like to sit?</legend>
        <p className="hint">Drag across the seats to mark your favorite area. Nearby seats still count, just less.</p>
        <ZonePicker
          layout={largestRoom}
          zone={{
            rowFrom: preferences.preferredRowFrom,
            rowTo: preferences.preferredRowTo,
            seatFrom: preferences.centerSeatFrom,
            seatTo: preferences.centerSeatTo,
          }}
          onChange={zone => update({
            preferredRowFrom: zone.rowFrom,
            preferredRowTo: zone.rowTo,
            centerSeatFrom: zone.seatFrom,
            centerSeatTo: zone.seatTo,
          })}
        />
        <FieldError messages={errors.preferredRowFrom} />
        <FieldError messages={errors.preferredRowTo} />
        <FieldError messages={errors.centerSeatFrom} />
        <FieldError messages={errors.centerSeatTo} />
      </fieldset>

      <fieldset>
        <legend>Where to look</legend>
        <LocationControl
          theaters={theaters}
          homeTheaterId={preferences.homeTheaterId}
          onHomeTheaterIdChange={id => update({ homeTheaterId: id })}
          radiusMiles={preferences.searchRadiusMiles}
          onRadiusMilesChange={miles => update({ searchRadiusMiles: miles })}
          coordinates={coordinates}
          onCoordinatesChange={setCoordinates}
        />
        <FieldError messages={errors.searchRadiusMiles} />
        <FieldError messages={errors.homeTheaterId} />
      </fieldset>

      <button type="submit">Save preferences</button>
      <p className="hint" role="status">{message}</p>
    </form>
  )
}
