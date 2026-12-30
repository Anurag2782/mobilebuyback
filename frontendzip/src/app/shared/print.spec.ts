import { printElement } from './print';

describe('printElement', () => {
  afterEach(() => { document.body.innerHTML = ''; document.body.classList.remove('printing'); vi.restoreAllMocks(); });

  it('prints only a copy of the element: it is placed in #print-root, the page is marked as printing, and everything is cleaned up afterwards', () => {
    document.body.innerHTML = '<div id="app"><div class="admin">menu</div><div class="bill">THE BILL</div></div>';
    let during: { root: string | undefined; marked: boolean } | undefined;
    const spy = vi.spyOn(window, 'print').mockImplementation(() => {
      during = { root: document.getElementById('print-root')?.textContent ?? undefined, marked: document.body.classList.contains('printing') };
    });
    printElement(document.querySelector('.bill') as HTMLElement);
    expect(spy).toHaveBeenCalledTimes(1);
    expect(during).toEqual({ root: 'THE BILL', marked: true });          // the copy contains only the bill, not the menu
    window.dispatchEvent(new Event('afterprint'));
    expect(document.getElementById('print-root')).toBeNull();
    expect(document.body.classList.contains('printing')).toBe(false);
    expect(document.querySelector('.bill')).toBeTruthy();                // the real page is untouched
  });
});
