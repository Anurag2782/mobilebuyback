import { Component, OnInit, inject, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { SelectionType } from '../core/api.models';
import { friendlyError } from '../core/api.service';
import { notBlank } from '../core/validators';
import { StateView } from '../shared/state-view';
import { AdminManagementApi } from './admin-management-api';
import { OptionAdmin, QuestionAdmin, QuestionCategory } from './management.models';

type Editor = { kind: 'question'; q: QuestionAdmin | null } | { kind: 'option'; q: QuestionAdmin; o: OptionAdmin | null } | null;

@Component({
  selector: 'app-admin-questions',
  imports: [ReactiveFormsModule, StateView],
  template: `
    <div class="head-row"><h2>Questions and answers</h2><button type="button" class="btn btn--primary" (click)="newQuestion()">Add question</button></div>
    <p class="muted">These are the questions customers answer. Switch a question off to hide it from customers. Prices come from the rules attached to each answer.</p>
    @if (message()) { <div class="banner banner--error" role="alert">{{ message() }}</div> }

    @if (editor(); as ed) {
      @if (ed.kind === 'question') {
        <form class="card" [formGroup]="qForm" (ngSubmit)="saveQuestion()" novalidate>
          <h3>{{ ed.q ? 'Edit question' : 'New question' }}</h3>
          <div class="form-grid">
            <label class="field wide"><span class="field__label">Question</span><input class="input" formControlName="text" maxlength="300" />
              @if (qForm.controls.text.touched && qForm.controls.text.invalid) { <span class="field__error" role="alert">Enter the question.</span> }</label>
            <label class="field wide"><span class="field__label">Help text <span class="muted">(optional)</span></span><input class="input" formControlName="helpText" maxlength="500" /></label>
            <label class="field"><span class="field__label">Topic</span><select class="input" formControlName="category">@for (c of categories; track c) { <option [value]="c">{{ c }}</option> }</select></label>
            <label class="field"><span class="field__label">Answer type</span><select class="input" formControlName="selectionType"><option value="Single">Pick one answer</option><option value="Multiple">Pick several answers</option></select></label>
            <label class="field"><span class="field__label">Display order</span><input class="input" type="number" min="0" max="10000" formControlName="sortOrder" /></label>
          </div>
          <label class="field"><span class="field__label">Ask this only when the answer is… <span class="muted">(follow-up question)</span></span>
            <select class="input" formControlName="showWhenOptionId">
              <option [ngValue]="null">Always ask it</option>
              @for (p of questions(); track p.id) {
                @if (p.id !== ed.q?.id) { @for (o of p.options; track o.id) { <option [ngValue]="o.id">{{ p.text }} → {{ o.label }}</option> } }
              }
            </select></label>
          <label class="field"><span class="field__label">Only for models whose name contains <span class="muted">(e.g. Fold, Flip; empty = all models)</span></span>
            <input class="input" formControlName="modelKeywords" maxlength="200" /></label>
          <label class="inline-check"><input type="checkbox" formControlName="isRequired" /> Customers must answer</label>
          <label class="inline-check"><input type="checkbox" formControlName="isActive" /> Show this question to customers</label>
          <div class="actions"><button class="btn btn--primary" type="submit" [disabled]="busy()">{{ busy() ? 'Saving…' : 'Save question' }}</button><button class="btn btn--ghost" type="button" (click)="editor.set(null)">Cancel</button></div>
        </form>
      } @else {
        <form class="card" [formGroup]="oForm" (ngSubmit)="saveOption()" novalidate>
          <h3>{{ ed.o ? 'Edit answer' : 'New answer' }} <span class="muted">for "{{ ed.q.text }}"</span></h3>
          <div class="form-grid">
            <label class="field"><span class="field__label">Answer</span><input class="input" formControlName="label" maxlength="200" />
              @if (oForm.controls.label.touched && oForm.controls.label.invalid) { <span class="field__error" role="alert">Enter the answer text.</span> }</label>
            <label class="field"><span class="field__label">Display order</span><input class="input" type="number" min="0" max="10000" formControlName="sortOrder" /></label>
            <label class="field wide"><span class="field__label">Description <span class="muted">(optional)</span></span><input class="input" formControlName="description" maxlength="500" /></label>
          </div>
          <label class="inline-check"><input type="checkbox" formControlName="isActive" /> Show this answer to customers</label>
          <p class="muted small">After adding an answer, create a pricing rule for it (Rules tab) if it should change the price.</p>
          <div class="actions"><button class="btn btn--primary" type="submit" [disabled]="busy()">{{ busy() ? 'Saving…' : 'Save answer' }}</button><button class="btn btn--ghost" type="button" (click)="editor.set(null)">Cancel</button></div>
        </form>
      }
    }

    @switch (state()) {
      @case ('loading') { <app-state-view kind="loading" /> }
      @case ('error') { <app-state-view kind="error" [message]="error()" (retry)="load()" /> }
      @default {
        @for (q of questions(); track q.id) {
          <section class="card qcard" [class.off]="!q.isActive">
            <div class="head-row"><div><h3>{{ q.text }}</h3>
              <span class="muted small">{{ q.category }} · {{ q.selectionType === 'Single' ? 'pick one' : 'pick several' }} · {{ q.isRequired ? 'required' : 'optional' }} · {{ q.isActive ? 'shown' : 'hidden' }}{{ q.showWhenOptionId ? ' · follow-up' : '' }}</span></div>
              <div class="actions"><button type="button" class="btn btn--secondary btn--sm" (click)="editQuestion(q)">Edit question</button>
                <button type="button" class="btn btn--secondary btn--sm" (click)="newOption(q)">Add answer</button></div></div>
            <ul>
              @for (o of q.options; track o.id) {
                <li [class.off]="!o.isActive"><span>{{ o.label }} <span class="muted small">({{ o.ruleCount }} rule{{ o.ruleCount === 1 ? '' : 's' }}{{ o.isActive ? '' : ', hidden' }})</span></span>
                  <button type="button" class="btn btn--ghost btn--sm" (click)="editOption(q, o)">Edit</button></li>
              }
            </ul>
          </section>
        } @empty { <app-state-view kind="empty" message="No questions yet." /> }
      }
    }
  `,
})
export class AdminQuestions implements OnInit {
  private readonly api = inject(AdminManagementApi);
  protected readonly categories: QuestionCategory[] = ['Screen', 'Body', 'Battery', 'Functionality', 'Repair', 'WaterDamage', 'Warranty', 'Accessories', 'Eligibility', 'Other'];
  protected readonly questions = signal<QuestionAdmin[]>([]);
  protected readonly editor = signal<Editor>(null);
  protected readonly state = signal<'loading' | 'error' | 'ready'>('loading');
  protected readonly error = signal('');
  protected readonly message = signal('');
  protected readonly busy = signal(false);
  protected readonly qForm = new FormGroup({
    text: new FormControl('', { nonNullable: true, validators: [Validators.required, notBlank, Validators.maxLength(300)] }),
    helpText: new FormControl('', { nonNullable: true }),
    category: new FormControl<QuestionCategory>('Other', { nonNullable: true }),
    selectionType: new FormControl<SelectionType>('Single', { nonNullable: true }),
    isRequired: new FormControl(true, { nonNullable: true }),
    isActive: new FormControl(true, { nonNullable: true }),
    sortOrder: new FormControl(0, { nonNullable: true }),
    showWhenOptionId: new FormControl<number | null>(null),
    modelKeywords: new FormControl('', { nonNullable: true }),
  });
  protected readonly oForm = new FormGroup({
    label: new FormControl('', { nonNullable: true, validators: [Validators.required, notBlank, Validators.maxLength(200)] }),
    description: new FormControl('', { nonNullable: true }),
    isActive: new FormControl(true, { nonNullable: true }),
    sortOrder: new FormControl(0, { nonNullable: true }),
  });

  ngOnInit(): void { this.load(); }

  load(): void {
    this.state.set('loading');
    this.api.questions().subscribe({
      next: q => { this.questions.set(q); this.state.set('ready'); },
      error: e => { this.error.set(friendlyError(e)); this.state.set('error'); },
    });
  }

  protected newQuestion(): void { this.message.set(''); this.qForm.reset({ text: '', helpText: '', category: 'Other', selectionType: 'Single', isRequired: true, isActive: true, sortOrder: this.questions().length + 1, showWhenOptionId: null, modelKeywords: '' }); this.editor.set({ kind: 'question', q: null }); }
  protected editQuestion(q: QuestionAdmin): void { this.message.set(''); this.qForm.reset({ text: q.text, helpText: q.helpText ?? '', category: q.category, selectionType: q.selectionType, isRequired: q.isRequired, isActive: q.isActive, sortOrder: q.sortOrder, showWhenOptionId: q.showWhenOptionId ?? null, modelKeywords: q.modelKeywords ?? '' }); this.editor.set({ kind: 'question', q }); }
  protected newOption(q: QuestionAdmin): void { this.message.set(''); this.oForm.reset({ label: '', description: '', isActive: true, sortOrder: q.options.length + 1 }); this.editor.set({ kind: 'option', q, o: null }); }
  protected editOption(q: QuestionAdmin, o: OptionAdmin): void { this.message.set(''); this.oForm.reset({ label: o.label, description: o.description ?? '', isActive: o.isActive, sortOrder: o.sortOrder }); this.editor.set({ kind: 'option', q, o }); }

  protected saveQuestion(): void {
    const ed = this.editor();
    if (ed?.kind !== 'question') return;
    if (this.qForm.invalid) { this.qForm.markAllAsTouched(); return; }
    const v = this.qForm.getRawValue();
    this.busy.set(true); this.message.set('');
    this.api.saveQuestion(ed.q?.id ?? null, { ...v, helpText: v.helpText.trim() || null }).subscribe({
      next: () => { this.busy.set(false); this.editor.set(null); this.load(); },
      error: e => { this.busy.set(false); this.message.set(friendlyError(e)); },
    });
  }

  protected saveOption(): void {
    const ed = this.editor();
    if (ed?.kind !== 'option') return;
    if (this.oForm.invalid) { this.oForm.markAllAsTouched(); return; }
    const v = this.oForm.getRawValue();
    this.busy.set(true); this.message.set('');
    this.api.saveOption(ed.q.id, ed.o?.id ?? null, { ...v, description: v.description.trim() || null }).subscribe({
      next: () => { this.busy.set(false); this.editor.set(null); this.load(); },
      error: e => { this.busy.set(false); this.message.set(friendlyError(e)); },
    });
  }
}
