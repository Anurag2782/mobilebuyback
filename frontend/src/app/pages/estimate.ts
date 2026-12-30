import { Component, OnInit, inject, input, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { ApiService, friendlyError } from '../core/api.service';
import { Quote } from '../core/api.models';
import { SellFlow } from '../core/sell-flow';
import { InrPipe } from '../shared/inr.pipe';
import { StateView } from '../shared/state-view';
import { Stepper } from '../shared/stepper';

@Component({
  selector: 'app-estimate',
  imports: [InrPipe, RouterLink, StateView, Stepper],
  template: `
    <div class="container page">
      <app-stepper [current]="3" />
      <a routerLink="/sell/condition" class="back">← Change my answers</a>

      @switch (status()) {
        @case ('loading') { <app-state-view kind="loading" message="Calculating your estimate…" /> }
        @case ('error') { <app-state-view kind="error" [message]="error()" (retry)="calculate()" /> }
        @default {
          @if (quote(); as q) {
            <h1>{{ q.brand }} {{ q.model }}</h1>
            <p class="muted">{{ q.ramGb }} GB RAM / {{ q.storageGb }} GB storage</p>

            @if (updated()) {
              <div class="banner banner--info" role="status">The estimate was updated because the store's prices changed. Please review it below.</div>
            }

            @if (q.outcome === 'Ineligible') {
              <div class="banner banner--error" role="alert">
                <strong>We can't buy this phone as described.</strong>
                <ul>@for (r of q.ineligibleReasons; track r) { <li>{{ r }}</li> }</ul>
                <p>If your answers were a mistake you can change them, or contact the store to discuss.</p>
              </div>
              <a class="btn btn--secondary" routerLink="/sell/condition">Change my answers</a>
              <a class="btn btn--ghost" routerLink="/sell">Start over</a>
            } @else {
              <div class="price card">
                <span class="muted">Indicative estimate</span>
                <span class="price__value">{{ q.estimatedValue | inr }}</span>
              </div>

              @if (q.outcome === 'ManualReviewRequired') {
                <div class="banner banner--warn" role="status">
                  <strong>Manual inspection needed</strong>
                  <ul>@for (w of q.warnings; track w) { <li>{{ w }}</li> }</ul>
                </div>
              }

              <h2>How we worked it out</h2>
              <table class="breakdown">
                <tbody>
                  <tr><th scope="row">Base value for this phone</th><td>{{ q.baseValue | inr }}</td></tr>
                  @for (d of q.deductions; track $index) {
                    <tr class="minus"><th scope="row">{{ d.label }}<small>{{ d.question }}</small></th><td>− {{ d.amount | inr }}</td></tr>
                  }
                  @for (b of q.bonuses; track $index) {
                    <tr class="plus"><th scope="row">{{ b.label }}<small>{{ b.question }}</small></th><td>+ {{ b.amount | inr }}</td></tr>
                  }
                  @if (q.deductionCapApplied) { <tr><th scope="row" colspan="2"><small>A maximum deduction limit was applied.</small></th></tr> }
                  @if (q.bonusCapApplied) { <tr><th scope="row" colspan="2"><small>A maximum bonus limit was applied.</small></th></tr> }
                </tbody>
                <tfoot><tr><th scope="row">Estimated value</th><td>{{ q.estimatedValue | inr }}</td></tr></tfoot>
              </table>

              <p class="note">{{ q.disclaimer }}</p>
              <a class="btn btn--primary btn--lg btn--block" routerLink="/sell/details">Continue: submit my request</a>
            }
          }
        }
      }
    </div>
  `,
})
export class Estimate implements OnInit {
  readonly updated = input<string>();                // ?updated=1 after a price change
  private readonly api = inject(ApiService);
  private readonly flow = inject(SellFlow);
  private readonly router = inject(Router);
  protected readonly quote = signal<Quote | null>(null);
  protected readonly status = signal<'loading' | 'error' | 'ready'>('loading');
  protected readonly error = signal('');

  ngOnInit(): void { this.calculate(); }

  /** The price always comes from the server; this page only displays it. */
  calculate(): void {
    const variant = this.flow.variant();
    const optionIds = this.flow.optionIds();
    if (!variant || !optionIds) { this.router.navigate(['/sell']); return; }
    this.status.set('loading');
    this.api.calculate(variant.id, optionIds).subscribe({
      next: q => { this.flow.quote.set(q); this.quote.set(q); this.status.set('ready'); },
      error: e => { this.error.set(friendlyError(e)); this.status.set('error'); },
    });
  }
}
