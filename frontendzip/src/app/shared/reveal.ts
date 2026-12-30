import { DestroyRef, Directive, ElementRef, inject } from '@angular/core';

/** Fades an element in when it scrolls into view. Without IntersectionObserver, or with "reduce motion", it is simply shown. */
@Directive({ selector: '[appReveal]', host: { class: 'reveal' } })
export class Reveal {
  constructor() {
    const el: HTMLElement = inject(ElementRef).nativeElement;
    const calm = typeof window.matchMedia === 'function' && window.matchMedia('(prefers-reduced-motion: reduce)').matches;
    if (calm || typeof IntersectionObserver === 'undefined') { el.classList.add('in'); return; }
    const io = new IntersectionObserver(([e]) => { if (e.isIntersecting) { el.classList.add('in'); io.disconnect(); } }, { threshold: 0.15 });
    io.observe(el);
    inject(DestroyRef).onDestroy(() => io.disconnect());
  }
}
