import { InrPipe } from './inr.pipe';

describe('InrPipe', () => {
  const pipe = new InrPipe();
  const norm = (s: string) => s.replace(/\u00a0/g, ' ');

  it('formats with Indian digit grouping', () => {
    expect(norm(pipe.transform(1250000))).toBe('₹12,50,000');
    expect(norm(pipe.transform(16160))).toBe('₹16,160');
  });
  it('keeps paise when present', () => expect(norm(pipe.transform(969.99))).toBe('₹969.99'));
  it('shows a dash for missing values', () => {
    expect(pipe.transform(null)).toBe('—');
    expect(pipe.transform(undefined)).toBe('—');
  });
});
