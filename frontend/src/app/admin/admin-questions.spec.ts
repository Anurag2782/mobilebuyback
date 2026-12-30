import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { AdminManagementApi } from './admin-management-api';
import { AdminQuestions } from './admin-questions';
import { QuestionAdmin } from './management.models';

const question: QuestionAdmin = { id: 3, code: 'screen', text: 'Screen condition?', helpText: null, category: 'Screen', selectionType: 'Single', showWhenOptionId: null, modelKeywords: null, isRequired: true, isActive: true, sortOrder: 1,
  options: [{ id: 11, questionId: 3, code: 'minor', label: 'Minor scratches', description: null, isActive: true, sortOrder: 1, ruleCount: 2 }, { id: 12, questionId: 3, code: 'old', label: 'Old answer', description: null, isActive: false, sortOrder: 2, ruleCount: 0 }] };

async function setup() {
  const api = { questions: vi.fn(() => of([question])), saveQuestion: vi.fn(() => of(question)), saveOption: vi.fn(() => of(question.options[0])) };
  await TestBed.configureTestingModule({ imports: [AdminQuestions], providers: [{ provide: AdminManagementApi, useValue: api }] }).compileComponents();
  const fixture = TestBed.createComponent(AdminQuestions);
  await fixture.whenStable();
  const el = fixture.nativeElement as HTMLElement;
  const click = async (text: string) => { (Array.from(el.querySelectorAll('button')).find(b => b.textContent?.trim() === text) as HTMLButtonElement).click(); await fixture.whenStable(); };
  const type = async (name: string, v: string) => { const i = el.querySelector(`[formControlName=${name}]`) as HTMLInputElement; i.value = v; i.dispatchEvent(new Event('input')); await fixture.whenStable(); };
  const submit = async () => { (el.querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit')); await fixture.whenStable(); };
  return { api, el, click, type, submit };
}

describe('AdminQuestions', () => {
  it('shows questions with their answers, rule counts and hidden answers', async () => {
    const { el } = await setup();
    expect(el.textContent).toContain('Screen condition?');
    expect(el.textContent).toContain('Minor scratches');
    expect(el.textContent).toContain('2 rules');
    expect(el.textContent).toContain('hidden');
  });

  it('adds an answer to a question', async () => {
    const { api, click, type, submit } = await setup();
    await click('Add answer');
    await type('label', 'Deep scratches');
    await submit();
    expect(api.saveOption).toHaveBeenCalledWith(3, null, { label: 'Deep scratches', description: null, isActive: true, sortOrder: 3 });
  });

  it('edits an existing answer', async () => {
    const { api, click, type, submit } = await setup();
    await click('Edit');
    await type('label', 'Light scratches');
    await submit();
    expect(api.saveOption).toHaveBeenCalledWith(3, 11, expect.objectContaining({ label: 'Light scratches' }));
  });

  it('will not save a blank answer or a blank question', async () => {
    const { api, click, submit } = await setup();
    await click('Add answer'); await submit();
    await click('Add question'); await submit();
    expect(api.saveOption).not.toHaveBeenCalled();
    expect(api.saveQuestion).not.toHaveBeenCalled();
  });

  it('adds a new question', async () => {
    const { api, click, type, submit } = await setup();
    await click('Add question');
    await type('text', 'Is the back glass cracked?');
    await submit();
    expect(api.saveQuestion).toHaveBeenCalledWith(null, expect.objectContaining({ text: 'Is the back glass cracked?', selectionType: 'Single', showWhenOptionId: null, modelKeywords: '', isRequired: true }));
  });
});
