import { Component, OnInit, inject, signal } from '@angular/core';
import { ReactiveFormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { ApiService, friendlyError } from '../core/api.service';
import { QuestionOption, Question } from '../core/api.models';
import { ConditionControl, ConditionForm, buildConditionForm, controlName, selectedOptionIds } from '../core/condition-form';
import { SellFlow } from '../core/sell-flow';
import { StateView } from '../shared/state-view';
import { Stepper } from '../shared/stepper';

@Component({
  selector: 'app-condition-form-page',
  imports: [ReactiveFormsModule, RouterLink, Stepper, StateView],
  template: `
    <div class="container page">
      <app-stepper [current]="2" />
      @if (flow.device(); as d) {
        <a [routerLink]="['/sell/model', d.id]" class="back">← Change version</a>
      }
      <h1>Tell us about your phone</h1>
      <p class="muted">{{ flow.device()?.name }} {{ flow.variant()?.label }}. Answer honestly: the shop will check the phone in person.</p>
      <div class="banner banner--info">Every question is optional. If you skip some, your estimate starts from the base price and the shop will check those points when it inspects your phone.</div>

      @switch (status()) {
        @case ('loading') { <app-state-view kind="loading" message="Loading questions…" /> }
        @case ('error') { <app-state-view kind="error" [message]="error()" (retry)="load()" /> }
        @default {
          @if (form(); as f) {
            <form [formGroup]="f" (ngSubmit)="submit()" novalidate>
              @for (q of questions(); track q.id) {
                <fieldset class="question" >
                  <legend>{{ q.text }} <span class="muted">(optional)</span></legend>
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
                </fieldset>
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
    if (!f || f.invalid) { f?.markAllAsTouched(); return; }
    this.flow.optionIds.set(selectedOptionIds(this.questions(), f));
    this.flow.quote.set(null);
    this.router.navigate(['/sell/estimate']);
  }
}
