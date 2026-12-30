import { fitWithin } from '../core/image-compress';

/** Shrinks a large catalogue picture, keeping transparent backgrounds (logos). Returns the original if it cannot. */
export async function preparePicture(file: File, maxSide = 800): Promise<File> {
  if (file.size <= 300 * 1024 || typeof createImageBitmap !== 'function') return file;
  try {
    const bitmap = await createImageBitmap(file, { imageOrientation: 'from-image' });
    const size = fitWithin(bitmap.width, bitmap.height, maxSide);
    const canvas = document.createElement('canvas');
    canvas.width = size.width; canvas.height = size.height;
    canvas.getContext('2d')!.drawImage(bitmap, 0, 0, size.width, size.height);
    bitmap.close?.();
    const blob = await new Promise<Blob | null>(done => canvas.toBlob(done, 'image/webp', 0.85));
    if (!blob || blob.size >= file.size) return file;
    const ext = blob.type === 'image/webp' ? 'webp' : 'png';      // some browsers cannot write WebP
    return new File([blob], file.name.replace(/\.[^.]*$/, '') + '.' + ext, { type: blob.type });
  } catch {
    return file;
  }
}
