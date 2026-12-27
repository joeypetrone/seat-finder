type FieldErrorProps = {
  messages: string[] | undefined
}

export function FieldError({ messages }: FieldErrorProps) {
  if (!messages || messages.length === 0) return null
  return <p className="field-error" role="alert">{messages.join(' ')}</p>
}
