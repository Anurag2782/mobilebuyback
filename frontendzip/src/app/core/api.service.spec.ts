import { HttpErrorResponse, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ApiService, friendlyError, problemOf } from './api.service';
import { SubmitPayload } from './api.models';

describe('ApiService', () => {
  let api: ApiService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    api = TestBed.inject(ApiService);
    http = TestBed.inject(HttpTestingController);
  });
  afterEach(() => http.verify());

  it('requests devices for a brand', () => {
    api.devices(3).subscribe();
    http.expectOne('/api/devices?brandId=3').flush([]);
  });

  it('posts the variant and chosen option ids to calculate the quote', () => {
    api.calculate(5, [1, 2]).subscribe();
    const req = http.expectOne('/api/quotes/calculate');
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ variantId: 5, optionIds: [1, 2] });
    req.flush({});
  });

  it('submits multipart data with the JSON payload and photo files', () => {
    const payload: SubmitPayload = { customerName: 'A B', mobile: '9876543210', email: 'a@example.com', city: 'Agra', variantId: 1, optionIds: [1],
      expectedEstimate: 1000, consentAccepted: true, pickup: null };
    const photo = new File(['x'], 'p.jpg', { type: 'image/jpeg' });
    api.submit(payload, [photo]).subscribe();
    const req = http.expectOne('/api/buyback-requests');
    const body = req.request.body as FormData;
    expect(body instanceof FormData).toBe(true);
    expect(JSON.parse(body.get('payload') as string)).toEqual(payload);
    expect((body.getAll('photos')[0] as File).name).toBe('p.jpg');
    req.flush({});
  });
});

describe('friendlyError', () => {
  const err = (status: number, error: unknown = null) => new HttpErrorResponse({ status, error });
  it('explains a network failure', () => expect(friendlyError(err(0))).toContain('Cannot reach the server'));
  it('explains rate limiting', () => expect(friendlyError(err(429))).toContain('Too many attempts'));
  it('joins validation messages from the API', () =>
    expect(friendlyError(err(400, { errors: { payload: ['Bad name.', 'Bad city.'] } }))).toBe('Bad name. Bad city.'));
  it('uses the problem detail when present', () => expect(friendlyError(err(422, { detail: 'Cannot buy.' }))).toBe('Cannot buy.'));
  it('hides server error details', () => expect(friendlyError(err(500, { detail: 'stack trace' }))).not.toContain('stack'));
  it('reads extra problem fields', () => expect(problemOf(err(409, { currentEstimate: 900 }))?.currentEstimate).toBe(900));
});
