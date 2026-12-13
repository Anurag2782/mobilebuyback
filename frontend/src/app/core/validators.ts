import { AbstractControl, ValidationErrors } from '@angular/forms';

/** Text made only of spaces counts as empty (Angular's `required` accepts it). */
export function notBlank(control: AbstractControl): ValidationErrors | null {
  return typeof control.value === 'string' && control.value.trim().length === 0 ? { blank: true } : null;
}

/** Same rule as the backend: 10 digits starting 6-9; +91, 91 and 0 prefixes are accepted. */
export function normalizeMobile(value: string): string {
  let d = (value ?? '').replace(/\D/g, '');
  if (d.length === 12 && d.startsWith('91')) d = d.slice(2);
  else if (d.length === 11 && d.startsWith('0')) d = d.slice(1);
  return d;
}

export function indianMobile(control: AbstractControl): ValidationErrors | null {
  const v = (control.value ?? '') as string;
  if (!v) return null;                       // "required" is a separate validator
  return /^[6-9]\d{9}$/.test(normalizeMobile(v)) ? null : { mobile: true };
}

/** Same shape check as the server: name@domain.tld, no spaces, no lists, no "Name <address>". */
export function emailAddress(control: AbstractControl): ValidationErrors | null {
  const v = ((control.value ?? '') as string).trim();
  if (!v) return null;                       // "required" is a separate validator
  return v.length >= 6 && v.length <= 200 && /^[^\s@,;<>]+@[^\s@,;<>]+\.[^\s@,;<>.]+$/.test(v) && !v.endsWith('.') ? null : { email: true };
}

export const MAX_PHOTOS = 5;
export const MAX_PHOTO_BYTES = 5 * 1024 * 1024;
const ALLOWED_TYPES = ['image/jpeg', 'image/png', 'image/webp'];

/** Friendly client-side checks. The server repeats them (never trust the browser). */
export function validatePhotos(files: File[]): string[] {
  const errors: string[] = [];
  if (files.length > MAX_PHOTOS) errors.push(`You can upload at most ${MAX_PHOTOS} photos.`);
  for (const f of files) {
    if (!ALLOWED_TYPES.includes(f.type)) errors.push(`${f.name}: only JPG, PNG or WebP photos are allowed.`);
    else if (f.size > MAX_PHOTO_BYTES) errors.push(`${f.name}: larger than 5 MB.`);
    else if (f.size === 0) errors.push(`${f.name}: the file is empty.`);
  }
  return errors;
}
