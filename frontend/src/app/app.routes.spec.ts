import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { routes } from './app.routes';

describe('customer routes', () => {
  for (const [url, path] of [['/track/recover', 'track/recover'], ['/bill', 'bill'], ['/bill/abc123', 'bill/:token'], ['/nothing-here', '**']]) {
    it(`${url} opens ${path}`, async () => {
      TestBed.configureTestingModule({ providers: [provideRouter(routes)] });
      const router = TestBed.inject(Router);
      await router.navigateByUrl(url);
      let r = router.routerState.snapshot.root;
      while (r.firstChild) r = r.firstChild;
      expect(r.routeConfig?.path).toBe(path);
    });
  }
});
