import { useState } from 'react'
import type { PointerEvent } from 'react'

export type Zone = {
  rowFrom: string
  rowTo: string
  seatFrom: number
  seatTo: number
}

type RoomLayout = {
  rows: string[]
  seatsPerRow: number
  aislesAfter: number[]
}

type SeatPosition = {
  row: string
  seat: number
}

type ZonePickerProps = {
  layout: RoomLayout
  zone: Zone
  onChange: (zone: Zone) => void
}

export function ZonePicker({ layout, zone, onChange }: ZonePickerProps) {
  // The seat a drag started on, or null when nothing is being dragged.
  const [dragStart, setDragStart] = useState<SeatPosition | null>(null)

  const seats = Array.from({ length: layout.seatsPerRow }, (_, i) => i + 1)
  const rowFromIndex = layout.rows.indexOf(zone.rowFrom)
  const rowToIndex = layout.rows.indexOf(zone.rowTo)

  // Takes any two opposite corners, so dragging up or left works and the zone is never backwards.
  function select(a: SeatPosition, b: SeatPosition) {
    const aRow = layout.rows.indexOf(a.row)
    const bRow = layout.rows.indexOf(b.row)
    onChange({
      rowFrom: layout.rows[Math.min(aRow, bRow)],
      rowTo: layout.rows[Math.max(aRow, bRow)],
      seatFrom: Math.min(a.seat, b.seat),
      seatTo: Math.max(a.seat, b.seat),
    })
  }

  function handlePointerDown(event: PointerEvent<HTMLDivElement>) {
    const position = seatAt(event)
    if (!position) return
    // Keeps the drag going when the pointer leaves the map.
    event.currentTarget.setPointerCapture(event.pointerId)
    setDragStart(position)
    select(position, position)
  }

  function handlePointerMove(event: PointerEvent<HTMLDivElement>) {
    if (!dragStart) return
    const position = seatAt(event)
    if (position) {
      select(dragStart, position)
    }
  }

  function isInZone(rowIndex: number, seat: number) {
    return rowIndex >= rowFromIndex && rowIndex <= rowToIndex && seat >= zone.seatFrom && seat <= zone.seatTo
  }

  const zoneStart = { row: zone.rowFrom, seat: zone.seatFrom }
  const zoneEnd = { row: zone.rowTo, seat: zone.seatTo }
  const rowOptions = layout.rows.map(row => <option key={row}>{row}</option>)
  const seatOptions = seats.map(seat => <option key={seat}>{seat}</option>)

  return (
    <div className="zone-picker">
      <div className="screen">Screen</div>
      {/* Dragging needs a pointer, so assistive tech skips the map and uses the exact fields below. */}
      <div
        className="seat-map"
        aria-hidden="true"
        onPointerDown={handlePointerDown}
        onPointerMove={handlePointerMove}
        onPointerUp={() => setDragStart(null)}
        onPointerCancel={() => setDragStart(null)}
      >
        {layout.rows.map((row, rowIndex) => (
          <div className="seat-row" key={row}>
            <span className="row-label">{row}</span>
            {seats.map(seat => (
              <span
                key={seat}
                className={[
                  'seat',
                  isInZone(rowIndex, seat) && 'in-zone',
                  layout.aislesAfter.includes(seat) && 'before-aisle',
                ].filter(Boolean).join(' ')}
                data-row={row}
                data-seat={seat}
              />
            ))}
          </div>
        ))}
      </div>
      <p className="zone-summary" aria-live="polite">
        Your area: rows {zone.rowFrom}–{zone.rowTo}, seats {zone.seatFrom}–{zone.seatTo}
      </p>

      <details>
        <summary>Set exact rows and seats</summary>
        <div className="field-grid">
          <label>
            Front row
            <select value={zone.rowFrom} onChange={e => select({ ...zoneStart, row: e.target.value }, zoneEnd)}>
              {rowOptions}
            </select>
          </label>
          <label>
            Back row
            <select value={zone.rowTo} onChange={e => select(zoneStart, { ...zoneEnd, row: e.target.value })}>
              {rowOptions}
            </select>
          </label>
          <label>
            First seat
            <select value={zone.seatFrom} onChange={e => select({ ...zoneStart, seat: Number(e.target.value) }, zoneEnd)}>
              {seatOptions}
            </select>
          </label>
          <label>
            Last seat
            <select value={zone.seatTo} onChange={e => select(zoneStart, { ...zoneEnd, seat: Number(e.target.value) })}>
              {seatOptions}
            </select>
          </label>
        </div>
      </details>
    </div>
  )
}

// Looks up the seat by screen position: once the map has captured the pointer, every event's target
// is the map itself, not the seat underneath.
function seatAt(event: PointerEvent): SeatPosition | null {
  const element = document.elementFromPoint(event.clientX, event.clientY)
  if (!(element instanceof HTMLElement)) return null
  const { row, seat } = element.dataset
  return row && seat ? { row, seat: Number(seat) } : null
}
