import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';

@Component({
  selector: 'app-not-found',
  imports: [RouterLink],
  template: `<div class="container page"><h1>Page not found</h1><p>We couldn't find that page.</p><a routerLink="/" class="btn btn--primary">Go to the home page</a></div>`,
})
export class NotFound {}
