import { FormControl } from '@angular/forms';
import { MAX_PHOTO_BYTES, indianMobile, normalizeMobile, notBlank, validatePhotos } from './validators';

const file = (name: string, type: string, size = 1000) => new File([new Uint8Array(size)], name, { type });

describe('indianMobile validator', () => {
  const check = (v: string) => indianMobile(new FormControl(v));
  it('accepts common formats', () => {
    for (const v of ['9876543210', '+91 98765 43210', '098765-43210', '919876543210']) expect(check(v)).toBeNull();
  });
  it('rejects bad numbers', () => {
    for (const v of ['5876543210', '12345', 'abcdefghij', '98765432101234']) expect(check(v)).toEqual({ mobile: true });
  });
  it('leaves empty to the required validator', () => expect(check('')).toBeNull());
  it('normalises to 10 digits', () => expect(normalizeMobile('+91 98765-43210')).toBe('9876543210'));
});

describe('validatePhotos', () => {
  it('accepts jpg, png and webp', () => {
    expect(validatePhotos([file('a.jpg', 'image/jpeg'), file('b.png', 'image/png'), file('c.webp', 'image/webp')])).toEqual([]);
  });
  it('rejects other types', () => expect(validatePhotos([file('a.pdf', 'application/pdf')]).length).toBe(1));
  it('rejects files over 5 MB', () => expect(validatePhotos([file('a.jpg', 'image/jpeg', MAX_PHOTO_BYTES + 1)]).length).toBe(1));
  it('rejects more than 5 photos', () => {
    const many = Array.from({ length: 6 }, (_, i) => file(`${i}.jpg`, 'image/jpeg'));
    expect(validatePhotos(many).length).toBe(1);
  });
});

describe('notBlank validator', () => {
  const check = (v: string | null) => notBlank(new FormControl(v));
  it('rejects text that is only spaces', () => { expect(check('   ')).toEqual({ blank: true }); expect(check('')).toEqual({ blank: true }); });
  it('accepts real text', () => expect(check(' Apple ')).toBeNull());
  it('ignores non-text values', () => expect(check(null)).toBeNull());
});
