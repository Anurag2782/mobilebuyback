import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { AdminManagementApi } from './admin-management-api';
import { InspectionPanel } from './inspection-panel';
import { Inspection } from './management.models';

const make = (o: Partial<Inspection> = {}): Inspection => ({
  canEditId: false, requestId: 7, reference: 'MB-1', requestStatus: 'UnderReview', canEdit: true, missingRequired: [], completedAt: null, completedByName: null, changes: [], preview: null,
  evidence: { requirements: { phonePhotosRequired: true, minPhonePhotos: 2, maxPhonePhotos: 8, idTypeRequired: true, idNumberRequired: true, idPhotoRequired: true, maxIdPhotos: 2, idTypes: ['Aadhaar', 'PAN', 'Other'], agentCanBuy: true, agentMaxOffer: null, agentReopenHours: 24 },
    phonePhotos: [], idPhotos: [], idType: null, idNumber: null, idRecordedByName: null, idRecordedAt: null },
  questions: [
    { id: 1, text: 'Screen?', helpText: null, selectionType: 'Single', showWhenOptionId: null, isRequired: true, options: [{ id: 10, label: 'Perfect' }, { id: 11, label: 'Cracked' }],
      selectedOptionIds: [10], setBy: 'Customer', setByName: 'Asha', customerOptionIds: [10] },
    { id: 2, text: 'IMEI matches?', helpText: null, selectionType: 'Single', showWhenOptionId: null, isRequired: true, options: [{ id: 20, label: 'Yes' }, { id: 21, label: 'No' }],
      selectedOptionIds: [], setBy: null, setByName: null, customerOptionIds: [] },
  ], ...o,
});

async function setup(data: Inspection, mode: 'admin' | 'agent' = 'agent') {
  const api = { inspection: vi.fn(() => of(data)), saveInspection: vi.fn(() => of(make({ completedAt: null }))), completeInspection: vi.fn(() => of(make({ completedAt: '2026-12-10T10:00:00Z', completedByName: 'Ravi' }))) };
  await TestBed.configureTestingModule({ imports: [InspectionPanel], providers: [{ provide: AdminManagementApi, useValue: api }] }).compileComponents();
  const fixture = TestBed.createComponent(InspectionPanel);
  fixture.componentRef.setInput('mode', mode); fixture.componentRef.setInput('id', 5);
  await fixture.whenStable();
  const el = fixture.nativeElement as HTMLElement;
  const click = async (sel: string, i = 0) => { (el.querySelectorAll(sel)[i] as HTMLElement).click(); await fixture.whenStable(); };
  const buttons = () => Array.from(el.querySelectorAll('button')) as HTMLButtonElement[];
  const button = (text: string) => buttons().find(b => b.textContent!.includes(text))!;
  return { api, el, click, button, fixture };
}

describe('InspectionPanel', () => {
  it('loads for the given mode and id, and shows what the customer said and which questions are required', async () => {
    const { api, el } = await setup(make({ missingRequired: ['IMEI matches?'] }));
    expect(api.inspection).toHaveBeenCalledWith('agent', 5);
    expect(el.textContent).toContain('Customer said: Perfect');
    expect(el.textContent).toContain('Customer did not answer');
    expect(el.textContent).toContain('Still to do (1)');
  });

  it('cannot complete while a mandatory question is unanswered', async () => {
    const { button } = await setup(make({ missingRequired: ['IMEI matches?'] }));
    expect(button('Complete inspection').disabled).toBe(true);
  });

  it('sends only the question that changed, asks for a reason when the customer answer is changed, and saves', async () => {
    const { api, el, click, button, fixture } = await setup(make({ missingRequired: ['IMEI matches?'] }));
    await click('input[name=iq1]', 1);                       // Screen: Perfect (customer) -> Cracked
    expect(el.textContent).toContain('required: you are changing what the customer said');
    expect(el.textContent).toContain('Not saved yet');
    const reason = el.querySelector('textarea') as HTMLTextAreaElement;
    reason.value = 'Crack not mentioned'; reason.dispatchEvent(new Event('input')); await fixture.whenStable();
    await click('button.btn--primary');
    expect(api.saveInspection).toHaveBeenCalledWith('agent', 5, { answers: [{ questionId: 1, optionIds: [11] }], reason: 'Crack not mentioned' });
    expect(button('Save').disabled).toBe(true);              // nothing unsaved after the refresh
  });

  it('filling in a question the customer skipped needs no reason', async () => {
    const { el, click } = await setup(make({ missingRequired: ['IMEI matches?'] }));
    await click('input[name=iq2]', 0);
    expect(el.textContent).toContain('(optional)');
  });

  it('completes the inspection when nothing is missing and nothing is unsaved', async () => {
    const { api, button, click } = await setup(make({ missingRequired: [] }));
    expect(button('Complete inspection').disabled).toBe(false);
    await click('button.btn--secondary.btn--lg');
    expect(api.completeInspection).toHaveBeenCalledWith('agent', 5);
  });

  it('locks the answers once an offer exists', async () => {
    const { el } = await setup(make({ canEdit: false, requestStatus: 'OfferMade' }));
    expect(el.textContent).toContain('Answers are locked');
    expect(el.querySelector('fieldset[disabled]')).toBeTruthy();
  });

  it('shows the price preview to the owner only when the server sends it, and the change history', async () => {
    const { el } = await setup(make({
      preview: { estimate: 15000, outcome: 'Estimated', baseValue: 18000, totalDeductions: 3000, totalBonuses: 0, originalEstimate: 16160, warnings: [] },
      changes: [{ id: 1, question: 'Screen?', previousAnswer: 'Perfect', previousSetBy: 'Customer', previousSetByName: 'Asha', newAnswer: 'Cracked', changedBy: 'PickupAgent', changedByName: 'Ravi', reason: 'Crack', at: '2026-12-10T09:00:00Z' }],
    }), 'admin');
    expect(el.textContent).toContain('Inspected value');
    expect(el.textContent).toContain('Changed by Ravi (pickup agent)');
    expect(el.textContent).toContain('customer: Asha');
  });
});
