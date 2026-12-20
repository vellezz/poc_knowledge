/**
 * What is stored, except the fields the user has changed: saving one field or reading the file again must not take away what
 * is being typed in another. Another file or another language starts from what is stored.
 */
export function typedOver<T extends object>(now: { place: string; stored: T }, before?: { source: { place: string; stored: T }; value: T }): T {
  if (!before || before.source.place !== now.place) return now.stored;
  const typed = before.value as Record<string, unknown>;
  const was = before.source.stored as Record<string, unknown>;
  return Object.fromEntries(Object.entries(now.stored).map(([field, stored]) => [field, typed[field] !== was[field] ? typed[field] : stored])) as T;
}
