/** "13:00" -> "1:00 PM". Used wherever the owner picks pickup times. */
export function formatTime(hhmm: string): string {
  const m = /^(\d{2}):(\d{2})$/.exec(hhmm);
  if (!m) return hhmm;
  const h = +m[1];
  return `${h % 12 === 0 ? 12 : h % 12}:${m[2]} ${h < 12 ? 'AM' : 'PM'}`;
}
export function formatHour(h: number): string { return formatTime(`${String(h).padStart(2, '0')}:00`); }
