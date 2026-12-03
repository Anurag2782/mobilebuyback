import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';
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
          <h1>Sell your old phone for <em>instant cash</em></h1>
          <p class="lead">Get an instant online estimate in two minutes. Then bring your phone to {{ site.shopName }}, or book a home pickup, for a quick inspection and the final offer.</p>
          <a class="btn btn--primary btn--lg" routerLink="/sell">Get my phone's price <app-icon name="arrow" [size]="20" /></a>
          <div class="chips">
            <span><app-icon name="zap" [size]="16" /> Instant estimate</span>
            <span><app-icon name="truck" [size]="16" /> Home pickup available</span>
            <span><app-icon name="shield" [size]="16" /> No obligation to sell</span>
          </div>
        </div>
        <div class="hero__card">
          <h2>Check your price in 4 simple steps</h2>
          <ul>
            <li><app-icon name="check" [size]="18" class="tick" /> Choose brand, model and storage</li>
            <li><app-icon name="check" [size]="18" class="tick" /> Answer a few condition questions</li>
            <li><app-icon name="check" [size]="18" class="tick" /> See how your price is worked out</li>
            <li><app-icon name="check" [size]="18" class="tick" /> Visit the shop or book a pickup</li>
          </ul>
          <app-pincode-checker />
        </div>
      </div>
    </section>

    <section class="container section" id="how">
      <h2>How it works</h2>
      <div class="steps">
        <div class="step"><span class="step__n">1</span><div class="step__icon"><app-icon name="phone" [size]="24" /></div><h3>Pick your phone</h3><p>Select the brand, model and RAM/storage.</p></div>
        <div class="step"><span class="step__n">2</span><div class="step__icon"><app-icon name="search" [size]="24" /></div><h3>Describe its condition</h3><p>Screen, body, battery and working parts. Be honest.</p></div>
        <div class="step"><span class="step__n">3</span><div class="step__icon"><app-icon name="rupee" [size]="24" /></div><h3>Get an estimate</h3><p>See the base value and every deduction, line by line.</p></div>
        <div class="step"><span class="step__n">4</span><div class="step__icon"><app-icon name="truck" [size]="24" /></div><h3>Visit or schedule pickup</h3><p>The shop inspects your phone and makes the final offer.</p></div>
      </div>
      <p class="note">The online price is an estimate. The final amount is confirmed after a physical inspection of your phone.</p>
    </section>

    <section class="container section">
      <h2>Why sell with us</h2>
      <div class="features">
        <div class="feature"><div class="step__icon"><app-icon name="zap" [size]="24" /></div><h3>Fast and simple</h3><p>No sign-up needed. Your estimate is ready in about two minutes.</p></div>
        <div class="feature"><div class="step__icon"><app-icon name="shield" [size]="24" /></div><h3>Transparent pricing</h3><p>Every deduction is shown, so you know exactly how the price was calculated.</p></div>
        <div class="feature"><div class="step__icon"><app-icon name="lock" [size]="24" /></div><h3>Your data stays private</h3><p>We only ask for what is needed to handle your request. No ID documents online.</p></div>
      </div>
    </section>

    <section class="container section" id="faq">
      <h2>Frequently asked questions</h2>
      <div class="faq">
        <details><summary>Is the online price final?<app-icon name="down" [size]="18" /></summary><p>No. It is an indicative estimate based on your answers. The shop inspects the phone in person and makes the final offer, which you are free to accept or refuse.</p></details>
        <details><summary>How is my price calculated?<app-icon name="down" [size]="18" /></summary><p>We start from the shop's base value for your exact model and storage, then subtract deductions for the condition you describe. You see every line before you submit.</p></details>
        <details><summary>Do I need to create an account?<app-icon name="down" [size]="18" /></summary><p>No. You only share your name, mobile number and city (and an address if you choose home pickup).</p></details>
        <details><summary>Can I sell a locked or lost phone?<app-icon name="down" [size]="18" /></summary><p>No. Phones with an active iCloud/Google/company lock, or that may be lost or stolen, cannot be bought. Remove the lock first.</p></details>
        <details><summary>How does home pickup work?<app-icon name="down" [size]="18" /></summary><p>Check your pincode above. If it is served, choose a same-day or next-day time slot when you submit your request. The shop will call you to confirm.</p></details>
        <details><summary>How do I get paid?<app-icon name="down" [size]="18" /></summary><p>After you accept the final offer, the shop pays you and records the payment. Ask the shop which payment modes it supports.</p></details>
      </div>
      <div class="cta"><h2>Ready to find out what your phone is worth?</h2><p>It takes about two minutes and there is no obligation.</p><a class="btn btn--white btn--lg" routerLink="/sell">Check my phone's price</a></div>
    </section>
  `,
})
export class Home { protected readonly site = SITE; }
