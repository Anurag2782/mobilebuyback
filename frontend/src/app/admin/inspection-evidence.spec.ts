import { TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';
import { HttpErrorResponse } from '@angular/common/http';
import { AdminManagementApi } from './admin-management-api';
import { InspectionEvidenceSection } from './inspection-evidence';
import { Inspection, InspectionEvidence } from './management.models';

const req = { phonePhotosRequired: true, minPhonePhotos: 2, maxPhonePhotos: 3, idTypeRequired: true, idNumberRequired: true, idPhotoRequired: true, maxIdPhotos: 1, idTypes: ['Aadhaar', 'PAN', 'Other'], agentCanBuy: true, agentMaxOffer: null, agentReopenHours: 24 };
const photo = (id: number, kind: 'PhonePhoto' | 'IdProof') => ({ id, kind, fileName: `p${id}.jpg`, sizeBytes: 1000, uploadedBy: 'PickupAgent' as const, uploadedByName: 'Ravi Kumar', at: '2026-12-10T09:00:00Z' });
const ev = (o: Partial<InspectionEvidence> = {}): InspectionEvidence => ({ requirements: req, phonePhotos: [], idPhotos: [], idType: null, idNumber: null, idRecordedByName: null, idRecordedAt: null, ...o });
const insp = (e: InspectionEvidence) => ({ requestId: 9, evidence: e, canEditId: true } as unknown as Inspection);

async function setup(evidence: InspectionEvidence, canEdit = true, api: Record<string, unknown> = {}) {
  const stub = {
    inspectionPhoto: vi.fn(() => of(new Blob(['x'], { type: 'image/jpeg' }))),
    uploadInspectionPhoto: vi.fn(() => of(insp(ev({ phonePhotos: [photo(1, 'PhonePhoto')] })))),
    deleteInspectionPhoto: vi.fn(() => of(insp(ev()))),
    saveIdentity: vi.fn(() => of(insp(ev({ idType: 'PAN', idNumber: 'ABCDE1234F' })))), ...api,
  };
  await TestBed.configureTestingModule({ imports: [InspectionEvidenceSection], providers: [{ provide: AdminManagementApi, useValue: stub }] }).compileComponents();
  const f = TestBed.createComponent(InspectionEvidenceSection);
  f.componentRef.setInput('mode', 'agent'); f.componentRef.setInput('id', 5); f.componentRef.setInput('evidence', evidence); f.componentRef.setInput('canEdit', canEdit); f.componentRef.setInput('canEditId', canEdit);
  const emitted: Inspection[] = []; f.componentInstance.updated.subscribe(d => emitted.push(d));
  await f.whenStable();
  const el = f.nativeElement as HTMLElement;
  const button = (t: string) => (Array.from(el.querySelectorAll('button')) as HTMLButtonElement[]).find(b => b.textContent!.includes(t));
  const pick = async (sel: string, file: File) => {
    const input = el.querySelector(sel) as HTMLInputElement;
    Object.defineProperty(input, 'files', { value: [file], configurable: true });
    input.dispatchEvent(new Event('change')); await f.whenStable(); await new Promise(r => setTimeout(r)); await f.whenStable();
  };
  return { stub, el, f, button, emitted, pick };
}

describe('InspectionEvidenceSection', () => {
  it('shows what the owner requires: counts, Required badges and the allowed ID types', async () => {
    const { el } = await setup(ev({ phonePhotos: [photo(1, 'PhonePhoto')] }));
    expect(el.textContent).toContain('Photos of the phone'); expect(el.textContent).toContain('1 added'); expect(el.textContent).toContain('at least 2 needed'); expect(el.textContent).toContain('up to 3');
    expect(el.textContent).toContain('Required');
    const options = Array.from(el.querySelectorAll('select option')).map(o => o.textContent!.trim());
    expect(options).toEqual(['Choose…', 'Aadhaar', 'PAN', 'Other']);
  });

  it('offers Take photo and Choose from gallery only while more photos are allowed', async () => {
    const full = await setup(ev({ phonePhotos: [photo(1, 'PhonePhoto'), photo(2, 'PhonePhoto'), photo(3, 'PhonePhoto')], idPhotos: [photo(4, 'IdProof')] }));
    expect(full.el.textContent).not.toContain('Take photo');
    TestBed.resetTestingModule();
    const open = await setup(ev());
    expect(open.el.textContent).toContain('Take photo'); expect(open.el.textContent).toContain('Choose from gallery');
    expect(open.el.querySelector('input[capture="environment"]')).toBeTruthy();
  });

  it('uploads a chosen phone photo and tells the panel about the new state', async () => {
    const { stub, emitted, pick, el } = await setup(ev());
    await pick('input[capture]', new File(['abc'], 'front.jpg', { type: 'image/jpeg' }));
    expect(stub.uploadInspectionPhoto).toHaveBeenCalledTimes(1);
    const [mode, id, kind, file] = (stub.uploadInspectionPhoto as ReturnType<typeof vi.fn>).mock.calls[0];
    expect([mode, id, kind, (file as File).name]).toEqual(['agent', 5, 'PhonePhoto', 'front.jpg']);
    expect(emitted.length).toBe(1); expect(el.textContent).toContain('photo(s) added');
  });

  it('shows the server message when an upload is refused', async () => {
    const err = new HttpErrorResponse({ status: 400, error: { title: 'Validation failed', detail: 'The photo is too large.', errors: { file: ['The photo is too large (max 5 MB).'] } } });
    const { el, pick } = await setup(ev(), true, { uploadInspectionPhoto: vi.fn(() => throwError(() => err)) });
    await pick('input[capture]', new File(['abc'], 'big.jpg', { type: 'image/jpeg' }));
    expect(el.querySelector('.banner--error')).toBeTruthy();
  });

  it('saves the ID type and number, only when something changed', async () => {
    const { stub, el, button, f } = await setup(ev());
    expect(button('Save ID details')!.disabled).toBe(true);
    const sel = el.querySelector('select') as HTMLSelectElement; sel.value = 'PAN'; sel.dispatchEvent(new Event('change')); await f.whenStable();
    const num = el.querySelector('input[name=idNumber]') as HTMLInputElement; num.value = 'abcde1234f'; num.dispatchEvent(new Event('input')); await f.whenStable();
    expect(button('Save ID details')!.disabled).toBe(false);
    button('Save ID details')!.click(); await f.whenStable();
    expect(stub.saveIdentity).toHaveBeenCalledWith('agent', 5, { idType: 'PAN', idNumber: 'abcde1234f' });
  });

  it('tells the agent that only the last 4 digits of an Aadhaar number are stored', async () => {
    const { el, f } = await setup(ev({ idType: 'Aadhaar', idNumber: 'XXXX XXXX 1234', idRecordedByName: 'Ravi Kumar', idRecordedAt: '2026-12-10T09:00:00Z' }));
    expect(el.textContent).toContain('last 4 digits'); expect(el.textContent).toContain('Recorded by Ravi Kumar');
    expect((el.querySelector('input[name=idNumber]') as HTMLInputElement).value).toBe('XXXX XXXX 1234');
    void f;
  });

  it('is read-only once an offer exists: no pickers, no delete, no save', async () => {
    const { el, button } = await setup(ev({ phonePhotos: [photo(1, 'PhonePhoto')] }), false);
    expect(el.textContent).not.toContain('Take photo'); expect(button('Delete')).toBeUndefined(); expect(button('Save ID details')).toBeUndefined();
    expect((el.querySelector('select') as HTMLSelectElement).disabled).toBe(true);
  });

  it('deletes a photo through the server', async () => {
    const { stub, button, emitted, f } = await setup(ev({ phonePhotos: [photo(7, 'PhonePhoto')] }));
    button('Delete')!.click(); await f.whenStable();
    expect(stub.deleteInspectionPhoto).toHaveBeenCalledWith('agent', 5, 7); expect(emitted.length).toBe(1);
  });
});
