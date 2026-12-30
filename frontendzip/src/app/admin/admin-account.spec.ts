import { FormControl } from '@angular/forms';
import { strongPassword } from './admin-account';

describe('strongPassword validator', () => {
  const check = (v: string) => strongPassword(new FormControl(v));
  it('accepts 10+ characters with a letter and a number', () => expect(check('Shop2026Owner')).toBeNull());
  it('rejects short, letter-only and number-only passwords', () => {
    for (const v of ['Ab1', 'abcdefghijkl', '1234567890123']) expect(check(v)).toEqual({ weak: true });
  });
  it('leaves empty to the required validator', () => expect(check('')).toBeNull());
});
