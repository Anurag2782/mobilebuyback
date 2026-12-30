import { TestBed } from '@angular/core/testing';
import { Device } from './api.models';
import { SellFlow } from './sell-flow';

const device = (id: number): Device => ({ id, brandId: 1, brandName: 'B', name: 'M' + id, slug: 'm', releaseYear: null, description: null, imageUrl: null });

describe('SellFlow', () => {
  it('clears later steps when a different phone is chosen', () => {
    const flow = TestBed.inject(SellFlow);
    flow.chooseDevice(device(1));
    flow.variant.set({ id: 9, ramGb: 4, storageGb: 128, label: 'x' });
    flow.optionIds.set([1, 2]);
    flow.chooseDevice(device(2));
    expect(flow.variant()).toBeNull();
    expect(flow.optionIds()).toBeNull();
    expect(flow.quote()).toBeNull();
  });

  it('reset clears everything but keeps cached questions', () => {
    const flow = TestBed.inject(SellFlow);
    flow.questions.set([]);
    flow.chooseDevice(device(1));
    flow.reset();
    expect(flow.device()).toBeNull();
    expect(flow.questions()).toEqual([]);
  });
});
