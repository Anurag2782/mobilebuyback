import { Component, OnInit, inject, signal } from '@angular/core';
import { ReactiveFormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { ApiService, friendlyError } from '../core/api.service';
import { QuestionOption, Question } from '../core/api.models';
import { ConditionControl, ConditionForm, buildConditionForm, controlName, selectedOptionIds } from '../core/condition-form';
import { SellFlow } from '../core/sell-flow';
import { StateView } from '../shared/state-view';
import { Stepper } from '../shared/stepper';
import { Icon } from '../shared/icon';

@Component({
  selector: 'app-condition-form-page',
  imports: [ReactiveFormsModule, RouterLink, Stepper, StateView, Icon],
  template: `
    <div class="container page">
      <app-stepper [current]="2" />
      @if (flow.device(); as d) {
        <a [routerLink]="['/sell/model', d.id]" class="back">← Change version</a>
      }
      <h1>Tell us about your phone</h1>
      <div class="pagehead"><span class="pill"><app-icon name="phone" [size]="16" /> {{ flow.device()?.name }} · {{ flow.variant()?.label }}</span></div>
      <p class="muted">Answer honestly: the shop will check the phone in person.</p>

      @switch (status()) {
        @case ('loading') { <app-state-view kind="loading" message="Loading questions…" /> }
        @case ('error') { <app-state-view kind="error" [message]="error()" (retry)="load()" /> }
        @default {
          @if (form(); as f) {
            <div class="progresstext"><span>{{ answered() }} of {{ requiredTotal() }} required questions answered</span><span>{{ pct() }}%</span></div>
            <div class="progress" role="progressbar" [attr.aria-valuenow]="pct()" aria-valuemin="0" aria-valuemax="100"><div class="progress__bar" [style.width.%]="pct()"></div></div>
            <form class="qform" [formGroup]="f" (ngSubmit)="submit()" novalidate>
              @for (q of questions(); track q.id) {
                <fieldset class="question" [class.question--invalid]="submitted() && ctrl(q).invalid">
                  <legend>{{ q.text }} @if (!q.isRequired) { <span class="muted">(optional)</span> }</legend>
                  @if (q.helpText) { <p class="muted small">{{ q.helpText }}</p> }
                  <div class="options">
                    @for (o of q.options; track o.id) {
                      <label class="option">
                        @if (q.selectionType === 'Single') {
                          <input type="radio" [name]="name(q)" [value]="o.id" [formControl]="ctrl(q)" />
                        } @else {
                          <input type="checkbox" [checked]="isChecked(q, o)" (change)="toggle(q, o, $any($event.target).checked)" />
                        }
                        <span>{{ o.label }}</span>
                      </label>
                    }
                  </div>
                  @if (submitted() && ctrl(q).invalid) { <p class="field__error" role="alert">Please choose an answer.</p> }
                </fieldset>
              }
              @if (submitted() && f.invalid) {
                <p class="field__error" role="alert">Some questions still need an answer.</p>
              }
              <button type="submit" class="btn btn--primary btn--lg btn--block">Get my estimate</button>
            </form>
          }
        }
      }
    </div>
  `,
})
export class ConditionFormPage implements OnInit {
  protected readonly flow = inject(SellFlow);
  private readonly api = inject(ApiService);
  private readonly router = inject(Router);
  protected readonly questions = signal<Question[]>([]);
  protected readonly form = signal<ConditionForm | null>(null);
  protected readonly status = signal<'loading' | 'error' | 'ready'>('loading');
  protected readonly error = signal('');
  protected readonly submitted = signal(false);

  ngOnInit(): void { this.load(); }

  load(): void {
    const cached = this.flow.questions();
    if (cached) { this.setup(cached); return; }
    this.status.set('loading');
    this.api.questions().subscribe({
      next: q => { this.flow.questions.set(q); this.setup(q); },
      error: e => { this.error.set(friendlyError(e)); this.status.set('error'); },
    });
  }

  private setup(qs: Question[]): void {
    const form = buildConditionForm(qs);
    // Coming back from the estimate page: restore earlier answers.
    const earlier = this.flow.optionIds();
    if (earlier) {
      for (const q of qs) {
        const picked = q.options.filter(o => earlier.includes(o.id)).map(o => o.id);
        form.controls[controlName(q)].setValue(q.selectionType === 'Single' ? (picked[0] ?? null) : picked);
      }
    }
    this.questions.set(qs);
    this.form.set(form);
    this.status.set('ready');
  }

  protected requiredTotal(): number { return this.questions().filter(q => q.isRequired).length; }
  protected answered(): number {
    return this.questions().filter(q => q.isRequired && (() => { const v = this.ctrl(q).value; return Array.isArray(v) ? v.length > 0 : v !== null; })()).length;
  }
  protected pct(): number { const t = this.requiredTotal(); return t === 0 ? 100 : Math.round((this.answered() / t) * 100); }

  protected name(q: Question): string { return controlName(q); }
  protected ctrl(q: Question): ConditionControl { return this.form()!.controls[controlName(q)]; }

  protected isChecked(q: Question, o: QuestionOption): boolean {
    const v = this.ctrl(q).value;
    return Array.isArray(v) && v.includes(o.id);
  }

  protected toggle(q: Question, o: QuestionOption, checked: boolean): void {
    const current = (this.ctrl(q).value as number[] | null) ?? [];
    this.ctrl(q).setValue(checked ? [...current, o.id] : current.filter(id => id !== o.id));
  }

  protected submit(): void {
    this.submitted.set(true);
    const f = this.form();
    if (!f || f.invalid) { f?.markAllAsTouched(); setTimeout(() => document.querySelector('.question--invalid')?.scrollIntoView?.({ behavior: 'smooth', block: 'center' }), 0); return; }
    this.flow.optionIds.set(selectedOptionIds(this.questions(), f));
    this.flow.quote.set(null);
    this.router.navigate(['/sell/estimate']);
  }
}
