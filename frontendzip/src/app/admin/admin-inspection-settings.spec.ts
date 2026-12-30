import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { AdminManagementApi } from './admin-management-api';
import { AdminInspectionSettings } from './admin-inspection-settings';

const loaded = { phonePhotosRequired: true, minPhonePhotos: 2, maxPhonePhotos: 8, idTypeRequired: true, idNumberRequired: true, idPhotoRequired: false, maxIdPhotos: 2, idTypes: ['Aadhaar', 'PAN'], agentCanBuy: true, agentMaxOffer: null, agentReopenHours: 24 };

async function setup() {
  const stub = { inspectionSettings: vi.fn(() => of(loaded)), saveInspectionSettings: vi.fn((b: unknown) => of({ ...(b as object) })) };
  await TestBed.configureTestingModule({ imports: [AdminInspectionSettings], providers: [{ provide: AdminManagementApi, useValue: stub }] }).compileComponents();
  const f = TestBed.createComponent(AdminInspectionSettings); await f.whenStable();
  const el = f.nativeElement as HTMLElement;
  return { stub, el, f };
}

describe('AdminInspectionSettings', () => {
  it('shows the current requirements', async () => {
    const { el } = await setup();
    const boxes = Array.from(el.querySelectorAll('input[type=checkbox]')) as HTMLInputElement[];
    expect(boxes.map(b => b.checked)).toEqual([true, true, true, true, false]);
    expect((el.querySelector('textarea') as HTMLTextAreaElement).value).toBe('Aadhaar\nPAN');
  });

  it('saves changes, turning the id type list into separate entries and dropping blank lines', async () => {
    const { stub, el, f } = await setup();
    const box = el.querySelector('input[formControlName=idPhotoRequired]') as HTMLInputElement; box.click(); await f.whenStable();
    const ta = el.querySelector('textarea') as HTMLTextAreaElement; ta.value = 'Aadhaar\n\n Driving licence \nPAN\n'; ta.dispatchEvent(new Event('input')); await f.whenStable();
    (el.querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit')); await f.whenStable();
    expect(stub.saveInspectionSettings).toHaveBeenCalledWith({ ...loaded, idPhotoRequired: true, idTypes: ['Aadhaar', 'Driving licence', 'PAN'] });
    expect(el.textContent).toContain('Saved');
  });

  it('does not send impossible numbers', async () => {
    const { stub, el, f } = await setup();
    const max = el.querySelector('input[formControlName=maxPhonePhotos]') as HTMLInputElement; max.value = '50'; max.dispatchEvent(new Event('input')); await f.whenStable();
    (el.querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit')); await f.whenStable();
    expect(stub.saveInspectionSettings).not.toHaveBeenCalled(); expect(el.textContent).toContain('check the numbers');
  });
});
