/** A calendar day some days after another, or before it for a number below zero: "2026-11-25" and 12 are "2026-12-07". */
export function addDays(day: string, days: number): string {
  const date = new Date(`${day}T00:00:00Z`);
  date.setUTCDate(date.getUTCDate() + days);
  return date.toISOString().slice(0, 10);
}
