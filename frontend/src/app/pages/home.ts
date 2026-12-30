import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ApiService } from '../core/api.service';
import { Brand } from '../core/api.models';
import { CatalogPicture } from '../shared/catalog-picture';
import { PictureMode } from '../core/picture-mode';
import { InrPipe } from '../shared/inr.pipe';
import { Reveal } from '../shared/reveal';
import { PhoneArt } from '../shared/phone-art';
import { SITE } from '../core/site-config';
import { Icon } from '../shared/icon';
import { PincodeChecker } from '../shared/pincode-checker';

@Component({
  selector: 'app-home',
  imports: [CatalogPicture, PhoneArt, Reveal, RouterLink, PincodeChecker, Icon, InrPipe],
  template: `
    <section class="h-hero">
      <div class="container h-hero__grid">
        <div>
          <h1 class="words"><span style="--d:0ms">Your</span> <span style="--d:90ms">old</span> <span style="--d:180ms">phone</span> <span style="--d:270ms">is</span> <span style="--d:360ms">still</span> <span style="--d:450ms">worth</span> <span style="--d:540ms">money.</span></h1>
          <p>Get your phone's estimated value in just 2 mins. Sell at {{ site.shopName }} or ask for a home pickup.</p>
          <ul><li><app-icon name="check" [size]="18" /> No account needed</li><li><app-icon name="check" [size]="18" /> No obligation to sell</li></ul>
        </div>
        <div class="h-art" aria-hidden="true"><app-phone-art /><span class="chip c1">Screen checked ✓</span><span class="chip c2">Battery ✓</span><span class="chip c3">₹ estimate</span></div>
        <div class="h-pick">
          <h2>Select your phone brand</h2>
          <div class="h-pick__grid">
            @for (b of brands().slice(0, 8); track b.id) {
              <a [routerLink]="['/sell/brand', b.id]">@if (pictures() === 'None') { <span aria-hidden="true">{{ b.name.charAt(0) }}</span> } @else { <app-catalog-picture kind="brand" [name]="b.name" [url]="b.imageUrl" /> }{{ b.name }}</a>
            }
            <a class="h-pick__all" routerLink="/sell"><span aria-hidden="true">+</span>All brands</a>
          </div>
        </div>
      </div>
    </section>

    @if (brands().length >= 4) {
      <section class="h-marquee" aria-label="Brands we buy">
        <div class="h-marquee__track">
          @for (copy of [0, 1]; track copy) {
            @for (b of brands(); track b.id) { <a [routerLink]="['/sell/brand', b.id]" [attr.aria-hidden]="copy === 1" [attr.tabindex]="copy === 1 ? -1 : null">{{ b.name }}</a> }
          }
        </div>
      </section>
    }

    <section class="container h-demo" appReveal>
      <div>
        <h2>Select a condition, watch your phone's value change.</h2>
        <p>Every deduction is shown to you. This is an example, not a price for your phone.</p>
        <div class="h-demo__chips">
          @for (x of issues; track x.label) {
            <button type="button" [attr.aria-pressed]="picked().includes(x.label)" (click)="toggle(x.label)">{{ x.label }}</button>
          }
        </div>
      </div>
      <div class="h-slip" aria-live="polite">
        <p><span>Example base value</span><b>₹18,000</b></p>
        @for (x of issues; track x.label) {
          @if (picked().includes(x.label)) { <p [class.plus]="x.amount > 0"><span>{{ x.label }}</span><b>{{ x.amount > 0 ? '+' : '−' }} {{ abs(x.amount) | inr }}</b></p> }
        }
        <p class="h-slip__total"><span>Example estimate</span><b>{{ shownTotal() | inr }}</b></p>
      </div>
    </section>

    <section class="h-how" id="how">
      <div class="container">
        <h2>From drawer to money in four steps</h2>
        <ol>
          <li appReveal style="transition-delay:0ms"><h3>Pick your phone</h3><p>Brand, model and storage.</p></li>
          <li appReveal style="transition-delay:120ms"><h3>Describe it</h3><p>Answer what you can about its condition.</p></li>
          <li appReveal style="transition-delay:240ms"><h3>See the estimate</h3><p>Base value and every deduction.</p></li>
          <li appReveal style="transition-delay:360ms"><h3>Hand it over</h3><p>We inspect it and make the final offer. You decide.</p></li>
        </ol>
      </div>
    </section>

    <section class="container h-cond" appReveal>
      <h2>What shape is your phone in?</h2>
      <p>A rough guide before you answer the questions. The inspection decides.</p>
      <div class="h-cond__grid">
        @for (c of conditions; track c.kind) {
          <article appReveal [style.transition-delay.ms]="$index * 90"><app-phone-art [kind]="c.kind" /><h3>{{ c.title }}</h3><p>{{ c.text }}</p></article>
        }
      </div>
    </section>

    <section class="container h-ready" appReveal>
      <h2>Before you hand it over</h2>
      <ol class="ready">
        @for (s of ready; track s.title) {
          <li><img [src]="'/ready/' + s.art + '.svg'" alt="" loading="lazy" width="64" height="64" /><div><h3>{{ s.title }}</h3><p>{{ s.text }}</p></div></li>
        }
      </ol>
    </section>

    <section class="container h-ways" appReveal>
      <div class="h-way">
        <app-icon name="home" [size]="32" />
        <h2>Visit the store</h2>
        <p>Bring your phone in, watch the inspection and get the final offer.</p>
        <a routerLink="/track" class="btn btn--secondary">Track my request</a>
      </div>
      <div class="h-way h-way--pickup">
        <app-icon name="truck" [size]="32" />
        <h2>Or we come to you</h2>
        <p>Home pickup is available in selected areas. Check yours.</p>
        <app-pincode-checker />
      </div>
    </section>

    <section class="container h-bento">
      <h2>Selling, minus the stress</h2>
      <div class="h-bento__grid">
          <article class="b1" appReveal style="transition-delay:0ms"><h3>Every rupee explained</h3><p>You see the base value and each deduction before you submit anything.</p><div class="bars" aria-hidden="true"><i style="--w:100%"></i><i style="--w:82%"></i><i style="--w:64%"></i></div></article>
          <article class="b2" appReveal style="transition-delay:80ms"><app-icon name="user" [size]="28" /><h3>No account needed</h3><p>Just your name, mobile and city. Email is optional.</p></article>
          <article class="b3" appReveal style="transition-delay:160ms"><app-icon name="truck" [size]="28" /><h3>We can come to you</h3><p>Home pickup in selected areas. Check your pincode above.</p></article>
          <article class="b4" appReveal style="transition-delay:240ms"><app-icon name="circlecheck" [size]="28" /><h3>You decide</h3><p>The final offer comes after inspection. Say no and nothing is owed.</p></article>
          <article class="b5" appReveal style="transition-delay:320ms"><app-icon name="mail" [size]="28" /><h3>A bill by email</h3><p>Add your email and the purchase bill is sent to your inbox.</p></article>
          <article class="b6" appReveal style="transition-delay:400ms"><app-icon name="search" [size]="28" /><h3>Track it online</h3><p>Use your reference number and mobile to see where your request is.</p></article>
      </div>
    </section>

    <section class="h-stats" appReveal>
      <div class="container">
        <p><b>2 min</b><span>to an estimate</span></p>
        <p><b>4</b><span>simple steps</span></p>
        <p><b>0</b><span>accounts to create</span></p>
        <p><b>100%</b><span>your decision</span></p>
      </div>
    </section>

    <section class="container h-compare" appReveal>
      <h2>Selling privately vs selling here</h2>
      <div class="h-compare__grid">
        <div class="h-compare__no">
          <h3>On your own</h3>
          <ul><li>Strangers messaging you at all hours</li><li>Haggling over every scratch</li><li>Meeting someone you do not know</li><li>Not sure what price is fair</li></ul>
        </div>
        <div class="h-compare__yes">
          <h3>With {{ site.shopName }}</h3>
          <ul><li>One estimate with every deduction shown</li><li>Inspection at the store or at your door</li><li>A written purchase bill</li><li>Track your request online</li></ul>
        </div>
      </div>
    </section>

    <section class="container section" id="faq">
      <h2>Frequently asked questions</h2>
      <div class="faq">
        <details><summary>Is the online price final?<app-icon name="down" [size]="18" /></summary><p>No. It is an indicative estimate based on your answers. The store inspects the phone in person and makes the final offer, which you are free to accept or refuse.</p></details>
        <details><summary>How is my phone's resale value determined?<app-icon name="down" [size]="18" /></summary><p>Your phone's estimated value is calculated based on its brand, model, age, storage capacity, physical condition, battery health and current market demand. We consider these factors to provide you with a fair and competitive resale estimate.</p></details>
        <details><summary>What happens after I submit?<app-icon name="down" [size]="18" /></summary><p>You get a reference number. The store contacts you to confirm the visit or pickup, inspects the phone and makes the final offer. You can follow each step on the Track page.</p></details>
        <details><summary>Do I need to create an account?<app-icon name="down" [size]="18" /></summary><p>No. You only share your name, mobile number and city (and an address if you choose home pickup).</p></details>
        <details><summary>Can I sell a locked or lost phone?<app-icon name="down" [size]="18" /></summary><p>No. Phones with an active iCloud/Google/company lock, or that may be lost or stolen, cannot be bought. Remove the lock first.</p></details>
        <details><summary>How does home pickup work?<app-icon name="down" [size]="18" /></summary><p>Check your pincode. If it is served, choose a same-day or next-day time slot when you submit. The store will call you to confirm.</p></details>
        <details><summary>How do I get paid?<app-icon name="down" [size]="18" /></summary><p>After you accept the final offer, the store pays you and records the payment. Ask the store which payment modes it supports.</p></details>
      </div>
      <div class="cta"><h2>Ready to find out what your phone is worth?</h2><p>It takes about two minutes and there is no obligation.</p><a class="btn btn--white btn--lg" routerLink="/sell">Check my phone's price</a></div>
    </section>
  `,
})
export class Home implements OnInit {
  protected readonly ready = [
    { art: 'backup', title: 'Back up your data', text: 'Save important photos, contacts, messages and files before handing over the device.' },
    { art: 'signout', title: 'Sign out of your accounts', text: 'Remove your Google or Apple account and turn off Find My iPhone / Find My Device.' },
    { art: 'sim', title: 'Remove SIM and memory cards', text: 'Take out the SIM and any external memory card.' },
    { art: 'reset', title: 'Reset your phone', text: 'Factory reset only after checking that your backup is complete.' },
    { art: 'documents', title: 'Keep your documents ready', text: 'Carry a valid government-issued ID. Bring the original box and purchase invoice if you have them.' },
  ];
  protected readonly conditions = [
    { kind: 'new', title: 'Like new', text: 'No marks you can see. Everything works.' },
    { kind: 'good', title: 'Good', text: 'Light scratches from normal use.' },
    { kind: 'fair', title: 'Fair', text: 'Clear scratches or dents, still working.' },
    { kind: 'broken', title: 'Damaged', text: 'Cracked glass or a part not working.' },
  ];
  protected readonly issues = [
    { label: 'Scratched screen', amount: -900 }, { label: 'Dented body', amount: -540 },
    { label: 'Weak battery', amount: -900 }, { label: 'Under warranty', amount: 500 },
  ];
  protected readonly picked = signal<string[]>(['Scratched screen']);
  protected readonly total = computed(() => this.issues.reduce((t, x) => t + (this.picked().includes(x.label) ? x.amount : 0), 18000));
  protected readonly abs = Math.abs;
  protected readonly shownTotal = signal(17100);
  private frame = 0;
  protected toggle(label: string): void {
    this.picked.update(p => p.includes(label) ? p.filter(x => x !== label) : [...p, label]);
    this.countTo(this.total());
  }

  /** The example price slides to its new value instead of jumping (instant with "reduce motion"). */
  private countTo(target: number): void {
    const from = this.shownTotal();
    const calm = typeof window.matchMedia === 'function' && window.matchMedia('(prefers-reduced-motion: reduce)').matches;
    if (calm || typeof requestAnimationFrame === 'undefined') { this.shownTotal.set(target); return; }
    cancelAnimationFrame(this.frame);
    const start = performance.now();
    const step = (now: number) => {
      const t = Math.min(1, (now - start) / 500);
      this.shownTotal.set(Math.round(from + (target - from) * (1 - Math.pow(1 - t, 3))));
      if (t < 1) this.frame = requestAnimationFrame(step);
    };
    this.frame = requestAnimationFrame(step);
  }

  private readonly api = inject(ApiService);
  protected readonly site = SITE;
  protected readonly brands = signal<Brand[]>([]);
  protected readonly pictures = inject(PictureMode).mode;
  ngOnInit(): void { this.api.brands().subscribe({ next: b => this.brands.set(b.slice(0, 12)), error: () => undefined }); }
}
