/**
 * Prints ONE element (the bill) and nothing else. The element is copied into a temporary area under <body>, every other part of the page
 * is hidden while printing (see "body.printing" in styles.scss), and the copy is removed afterwards. This avoids printing the admin menu,
 * the request page around the bill, or blank extra pages, whatever the page looks like.
 */
export function printElement(source: HTMLElement): void {
  const root = document.createElement('div');
  root.id = 'print-root';
  root.appendChild(source.cloneNode(true));
  document.body.appendChild(root);
  document.body.classList.add('printing');
  const cleanup = () => { root.remove(); document.body.classList.remove('printing'); window.removeEventListener('afterprint', cleanup); };
  window.addEventListener('afterprint', cleanup);
  window.setTimeout(cleanup, 120_000);                // safety net if a browser never reports "afterprint"
  window.print();
}

/** Prints the bill that is currently on the page. */
export function printBill(): void {
  const bill = document.querySelector('app-invoice-sheet .bill') as HTMLElement | null;
  if (bill) printElement(bill); else window.print();
}
