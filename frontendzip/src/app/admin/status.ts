import { RequestStatus } from './admin.models';

export const STATUSES: RequestStatus[] = ['New', 'UnderReview', 'OfferMade', 'Accepted', 'Completed', 'Rejected', 'Cancelled'];

export const STATUS_LABELS: Record<RequestStatus, string> = {
  New: 'New', UnderReview: 'Under review', OfferMade: 'Offer made', Accepted: 'Accepted',
  Completed: 'Completed', Rejected: 'Rejected', Cancelled: 'Cancelled',
};

export function statusLabel(s: RequestStatus | null | undefined): string { return s ? STATUS_LABELS[s] : '—'; }

/** CSS class used for the coloured status badge. */
export function statusClass(s: RequestStatus): string {
  switch (s) {
    case 'New': return 'badge--new';
    case 'UnderReview': case 'OfferMade': return 'badge--progress';
    case 'Accepted': case 'Completed': return 'badge--good';
    default: return 'badge--bad';
  }
}
