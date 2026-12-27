// Messages by form field, using the API's JSON field names ("partySize").
export type FieldErrors = Partial<Record<string, string[]>>

/**
 * Reads the messages out of a 400 from the API. Every 400 has the same shape:
 * { errors: { partySize: ["The field ..."] } }.
 * Returns an empty object when the body is something else, such as a proxy's error page.
 */
export async function readFieldErrors(response: Response): Promise<FieldErrors> {
  try {
    const body: unknown = await response.json()
    if (typeof body === 'object' && body !== null && 'errors' in body
        && typeof body.errors === 'object' && body.errors !== null) {
      return body.errors as FieldErrors
    }
  } catch {
    // Not JSON: the caller shows a general message instead.
  }
  return {}
}
