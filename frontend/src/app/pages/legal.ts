import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';

@Component({
  selector: 'app-legal',
  imports: [RouterLink],
  template: `
    <div class="container page prose">
      <h1>Terms and privacy notice</h1>
      <p class="banner banner--warn">Draft text. The store owner should review it (ideally with a legal adviser) before the website goes live.</p>

      <h2>About the estimate</h2>
      <ul>
        <li>The price shown online is an <strong>indicative estimate</strong> based on your answers. It is not an offer and not a guaranteed price.</li>
        <li>The store will inspect your phone in person and make a <strong>final offer</strong>, which can be higher or lower than the estimate.</li>
        <li>You are free to accept or refuse the final offer. You are under no obligation to sell.</li>
        <li>Phones that are locked, reported lost or stolen, or that you are not entitled to sell cannot be bought.</li>
      </ul>

      <h2>What information we collect</h2>
      <ul>
        <li>Your name, mobile number and city, so the store can contact you about your request.</li>
        <li>Your full address and pincode, <strong>only if you choose home pickup</strong>, so the store can collect the phone.</li>
        <li>Your phone's details and your answers about its condition.</li>
        <li>Photos of the phone, only if you choose to upload them.</li>
      </ul>
      <p>We do not ask for Aadhaar or other identity documents on this website.</p>

      <h2>How we use it</h2>
      <p>Only to prepare your estimate, handle your request and, if you sell, keep a purchase record. We do not sell your information.
         Access is limited to the store owner. Data is kept for a period to be confirmed by the store. To ask for your information to be corrected or deleted, contact the store and quote your reference number.</p>

      <a routerLink="/sell" class="btn btn--primary">Check my phone's price</a>
    </div>
  `,
})
export class Legal {}
