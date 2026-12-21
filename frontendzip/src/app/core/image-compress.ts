/** Phone cameras make 4-12 MB photos; the server accepts 5 MB. We shrink the photo in the browser before uploading. */
export const MAX_UPLOAD_BYTES = 5 * 1024 * 1024;
export const MAX_SIDE_PX = 1600;

/** New size that fits inside max x max, keeping the shape. Never makes a picture bigger. */
export function fitWithin(width: number, height: number, max: number): { width: number; height: number } {
  if (width <= 0 || height <= 0) return { width, height };
  const scale = Math.min(1, max / Math.max(width, height));
  return { width: Math.max(1, Math.round(width * scale)), height: Math.max(1, Math.round(height * scale)) };
}

/** True when the file is worth shrinking: too big for the server, or clearly bigger than needed. */
export function shouldCompress(file: { type: string; size: number }): boolean {
  return file.type.startsWith('image/') && file.type !== 'image/gif' && file.size > 600 * 1024;
}

/** Same name with a .jpg ending (the shrunk picture is a JPEG). */
export function jpgName(name: string): string {
  const dot = name.lastIndexOf('.');
  return (dot > 0 ? name.slice(0, dot) : name || 'photo') + '.jpg';
}

/**
 * Returns a smaller JPEG when that helps; otherwise (or if the browser cannot do it) returns the original file unchanged,
 * and the server will say clearly if it is still too large.
 */
export async function prepareImage(file: File, maxSide = MAX_SIDE_PX, quality = 0.82): Promise<File> {
  if (!shouldCompress(file) || typeof createImageBitmap !== 'function') return file;
  try {
    const bitmap = await createImageBitmap(file, { imageOrientation: 'from-image' });
    const { width, height } = fitWithin(bitmap.width, bitmap.height, maxSide);
    const canvas = document.createElement('canvas');
    canvas.width = width; canvas.height = height;
    const ctx = canvas.getContext('2d');
    if (!ctx) return file;
    ctx.drawImage(bitmap, 0, 0, width, height);
    bitmap.close?.();
    const blob = await new Promise<Blob | null>(res => canvas.toBlob(res, 'image/jpeg', quality));
    if (!blob || (blob.size >= file.size && file.size <= MAX_UPLOAD_BYTES)) return file;
    return new File([blob], jpgName(file.name), { type: 'image/jpeg', lastModified: Date.now() });
  } catch {
    return file;
  }
}
