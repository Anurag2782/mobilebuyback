import { fitWithin, jpgName, shouldCompress } from './image-compress';

describe('image helpers', () => {
  it('shrinks big pictures to fit, keeping the shape', () => {
    expect(fitWithin(4000, 3000, 1600)).toEqual({ width: 1600, height: 1200 });
    expect(fitWithin(3000, 4000, 1600)).toEqual({ width: 1200, height: 1600 });
  });
  it('never makes a small picture bigger', () => { expect(fitWithin(800, 600, 1600)).toEqual({ width: 800, height: 600 }); });
  it('never produces a zero-sized picture', () => { expect(fitWithin(5000, 1, 1600)).toEqual({ width: 1600, height: 1 }); });
  it('only compresses real, larger images (not small files, gifs or non-images)', () => {
    expect(shouldCompress({ type: 'image/jpeg', size: 6 * 1024 * 1024 })).toBe(true);
    expect(shouldCompress({ type: 'image/jpeg', size: 100 * 1024 })).toBe(false);
    expect(shouldCompress({ type: 'image/gif', size: 6 * 1024 * 1024 })).toBe(false);
    expect(shouldCompress({ type: 'application/pdf', size: 6 * 1024 * 1024 })).toBe(false);
  });
  it('names the shrunk file .jpg', () => {
    expect(jpgName('IMG_1234.HEIC')).toBe('IMG_1234.jpg');
    expect(jpgName('photo')).toBe('photo.jpg');
    expect(jpgName('a.b.png')).toBe('a.b.jpg');
  });
});
