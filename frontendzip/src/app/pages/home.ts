import { Component, OnInit, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ApiService } from '../core/api.service';
import { Brand } from '../core/api.models';
import { SITE } from '../core/site-config';
import { Icon } from '../shared/icon';
import { PincodeChecker } from '../shared/pincode-checker';

@Component({
  selector: 'app-home',
  imports: [RouterLink, PincodeChecker, Icon],
  template: `
    <section class="hero">
      <div class="container hero__grid">
        <div>
          <span class="eyebrow"><app-icon name="zap" [size]="14" /> Instant online estimate</span>
          <h1>Sell your old phone for <em>instant cash</em></h1>
          <p class="lead">Tell us about your phone and see a transparent price in two minutes. Then visit {{ site.shopName }} or book a home pickup for the inspection and final offer.</p>
          <div class="actions">
            <a class="btn btn--primary btn--lg" routerLink="/sell">Get my phone's price <app-icon name="arrow" [size]="20" /></a>
            <a class="btn btn--glass btn--lg" routerLink="/track">Track my request</a>
          </div>
          <div class="chips">
            <span><app-icon name="truck" [size]="16" /> Home pickup in selected areas</span>
            <span><app-icon name="shield" [size]="16" /> No obligation to sell</span>
            <span><app-icon name="lock" [size]="16" /> No ID uploads online</span>
          </div>
        </div>
        <div class="hero__visual" aria-hidden="true">
          <svg viewBox="0 0 320 420" class="hero__art">
            <defs><linearGradient id="screen" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#34d399" /><stop offset="1" stop-color="#047857" /></linearGradient></defs>
            <rect x="70" y="20" width="180" height="380" rx="32" fill="#0b1b3a" stroke="#ffffff" stroke-opacity=".3" stroke-width="3" />
            <rect x="82" y="38" width="156" height="344" rx="22" fill="url(#screen)" />
            <rect x="132" y="46" width="56" height="9" rx="4.5" fill="#0b1b3a" />
            <text x="160" y="150" text-anchor="middle" fill="#fff" fill-opacity=".85" font-size="13">Example estimate</text>
            <text x="160" y="192" text-anchor="middle" fill="#fff" font-size="34" font-weight="800">₹ 18,000</text>
            <rect x="108" y="226" width="104" height="8" rx="4" fill="#fff" fill-opacity=".35" /><rect x="120" y="244" width="80" height="8" rx="4" fill="#fff" fill-opacity=".25" />
            <rect x="110" y="316" width="100" height="34" rx="17" fill="#fff" /><text x="160" y="338" text-anchor="middle" fill="#047857" font-size="13" font-weight="700">Sell now</text>
          </svg>
          <div class="floaty floaty--a"><app-icon name="check" [size]="16" /> Price in 2 minutes</div>
          <div class="floaty floaty--b"><app-icon name="truck" [size]="16" /> Pickup at home</div>
        </div>
      </div>
    </section>

    <section class="container trust">
      <div><app-icon name="zap" [size]="22" /><strong>Instant</strong><span>estimate online</span></div>
      <div><app-icon name="rupee" [size]="22" /><strong>Transparent</strong><span>line-by-line pricing</span></div>
      <div><app-icon name="truck" [size]="22" /><strong>Convenient</strong><span>visit or pickup</span></div>
      <div><app-icon name="shield" [size]="22" /><strong>Safe</strong><span>no obligation</span></div>
    </section>

    @if (brands().length) {
      <section class="container section">
        <div class="head-row"><h2>Choose your brand</h2><a routerLink="/sell" class="btn btn--ghost btn--sm">See all <app-icon name="right" [size]="16" /></a></div>
        <div class="grid">
          @for (b of brands(); track b.id) {
            <a class="card choice" [routerLink]="['/sell/brand', b.id]"><span class="avatar">{{ b.name.charAt(0) }}</span>{{ b.name }}</a>
          }
        </div>
      </section>
    }

    <section class="container section" id="how">
      <h2>How it works</h2>
      <div class="steps">
        <div class="step"><span class="step__n">1</span><div class="step__icon"><app-icon name="phone" [size]="24" /></div><h3>Pick your phone</h3><p>Select the brand, model and RAM/storage.</p></div>
        <div class="step"><span class="step__n">2</span><div class="step__icon"><app-icon name="search" [size]="24" /></div><h3>Describe its condition</h3><p>Screen, body, battery and working parts. Be honest.</p></div>
        <div class="step"><span class="step__n">3</span><div class="step__icon"><app-icon name="rupee" [size]="24" /></div><h3>Get an estimate</h3><p>See the base value and every deduction.</p></div>
        <div class="step"><span class="step__n">4</span><div class="step__icon"><app-icon name="truck" [size]="24" /></div><h3>Visit or schedule pickup</h3><p>The shop inspects your phone and makes the final offer.</p></div>
      </div>
    </section>

    <section class="container section">
      <div class="sample">
        <div>
          <h2>See exactly how your price is worked out</h2>
          <p class="muted">No hidden cuts. You see the shop's base value for your phone, then each deduction or bonus for the condition you describe. The final price is confirmed after a physical inspection.</p>
          <a class="btn btn--primary" routerLink="/sell">Try it with your phone</a>
        </div>
        <table class="breakdown" aria-label="Illustrative example of a price breakdown">
          <caption>Illustrative example only, not a real price</caption>
          <tbody>
            <tr><th scope="row">Base value</th><td>₹18,000</td></tr>
            <tr class="minus"><th scope="row">Screen scratches<small>Minor scratches</small></th><td>− ₹900</td></tr>
            <tr class="minus"><th scope="row">Body dents<small>Minor dents</small></th><td>− ₹540</td></tr>
            <tr class="minus"><th scope="row">Battery<small>Moderate wear</small></th><td>− ₹900</td></tr>
            <tr class="plus"><th scope="row">Valid warranty<small>With proof</small></th><td>+ ₹500</td></tr>
          </tbody>
          <tfoot><tr><th scope="row">Estimated value</th><td>₹16,160</td></tr></tfoot>
        </table>
      </div>
    </section>

    <section class="container section">
      <h2>Sell the way that suits you</h2>
      <div class="ways">
        <div class="card way"><div class="step__icon"><app-icon name="home" [size]="24" /></div><h3>Visit our shop</h3><p>Bring your phone, charger and a valid ID. Inspection takes a few minutes and you get the final offer on the spot.</p></div>
        <div class="card way"><div class="step__icon"><app-icon name="truck" [size]="24" /></div><h3>Home pickup</h3><p>Choose a same-day or next-day slot. Check if we serve your area:</p><app-pincode-checker /></div>
        <div class="card way"><div class="step__icon"><app-icon name="clock" [size]="24" /></div><h3>Track anytime</h3><p>After you submit, follow every step of your request with your reference number and mobile number.</p><a class="btn btn--secondary" routerLink="/track">Track my request</a></div>
      </div>
    </section>

    <section class="container section">
      <h2>Why sell with us</h2>
      <div class="features">
        <div class="feature"><div class="step__icon"><app-icon name="zap" [size]="24" /></div><h3>Fast and simple</h3><p>No sign-up needed. Your estimate is ready in about two minutes.</p></div>
        <div class="feature"><div class="step__icon"><app-icon name="shield" [size]="24" /></div><h3>Transparent pricing</h3><p>Every deduction is shown, so you know how the price was calculated.</p></div>
        <div class="feature"><div class="step__icon"><app-icon name="lock" [size]="24" /></div><h3>Your data stays private</h3><p>We only ask for what is needed to handle your request. No ID documents online.</p></div>
      </div>
    </section>

    <section class="container section" id="faq">
      <h2>Frequently asked questions</h2>
      <div class="faq">
        <details><summary>Is the online price final?<app-icon name="down" [size]="18" /></summary><p>No. It is an indicative estimate based on your answers. The shop inspects the phone in person and makes the final offer, which you are free to accept or refuse.</p></details>
        <details><summary>How is my price calculated?<app-icon name="down" [size]="18" /></summary><p>We start from the shop's base value for your exact model and storage, then subtract deductions for the condition you describe. You see every line before you submit.</p></details>
        <details><summary>What happens after I submit?<app-icon name="down" [size]="18" /></summary><p>You get a reference number. The shop contacts you to confirm the visit or pickup, inspects the phone and makes the final offer. You can follow each step on the Track page.</p></details>
        <details><summary>Do I need to create an account?<app-icon name="down" [size]="18" /></summary><p>No. You only share your name, mobile number and city (and an address if you choose home pickup).</p></details>
        <details><summary>Can I sell a locked or lost phone?<app-icon name="down" [size]="18" /></summary><p>No. Phones with an active iCloud/Google/company lock, or that may be lost or stolen, cannot be bought. Remove the lock first.</p></details>
        <details><summary>How does home pickup work?<app-icon name="down" [size]="18" /></summary><p>Check your pincode. If it is served, choose a same-day or next-day time slot when you submit. The shop will call you to confirm.</p></details>
        <details><summary>How do I get paid?<app-icon name="down" [size]="18" /></summary><p>After you accept the final offer, the shop pays you and records the payment. Ask the shop which payment modes it supports.</p></details>
      </div>
      <div class="cta"><h2>Ready to find out what your phone is worth?</h2><p>It takes about two minutes and there is no obligation.</p><a class="btn btn--white btn--lg" routerLink="/sell">Check my phone's price</a></div>
    </section>
  `,
})
export class Home implements OnInit {
  private readonly api = inject(ApiService);
  protected readonly site = SITE;
  protected readonly brands = signal<Brand[]>([]);
  ngOnInit(): void { this.api.brands().subscribe({ next: b => this.brands.set(b.slice(0, 12)), error: () => undefined }); }
}
