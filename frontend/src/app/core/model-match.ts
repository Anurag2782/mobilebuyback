/** A question with keywords is only asked for models whose name contains one of them. */
export function appliesToModel(keywords: string | null | undefined, model: string): boolean {
  const words = (keywords ?? '').split(',').map(k => k.trim().toLowerCase()).filter(Boolean);
  return words.length === 0 || words.some(k => model.toLowerCase().includes(k));
}
