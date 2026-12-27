// Hand-written to match the API's response records in api/SeatFinder.Api/Contracts.
// Nothing checks the two stay in sync, so change both together.

export type BestSeats = {
  row: string
  seatNumbers: number[]
}

export type ShowingSummary = {
  id: number
  theaterId: number
  theaterName: string
  auditoriumId: number
  auditoriumName: string
  movieTitle: string
  rating: string | null
  startsAt: string
  openSeats: number
  totalSeats: number
}

export type RankedShowing = ShowingSummary & {
  score: number
  bestSeats: BestSeats
  distanceMiles: number | null
}

export type SeatStatus = 'Open' | 'Taken'
