import { FormControl, FormGroup } from '@angular/forms';
import { Question } from './api.models';

export type ConditionControl = FormControl<number | number[] | null>;
export type ConditionForm = FormGroup<Record<string, ConditionControl>>;

export const controlName = (q: Question): string => `q${q.id}`;

/** One control per question. Nothing is compulsory online: skipped answers are checked at the physical inspection.
 *  (isRequired on the server means "mandatory at inspection".) One control per question: a number (single choice) or number[] (multiple choice). */
export function buildConditionForm(questions: Question[]): ConditionForm {
  const controls: Record<string, ConditionControl> = {};
  for (const q of questions) {
    controls[controlName(q)] = q.selectionType === 'Single'
      ? new FormControl<number | number[] | null>(null)
      : new FormControl<number | number[] | null>([]);
  }
  return new FormGroup(controls);
}

/** Flatten the form value into the list of chosen option ids the API expects. */
export function selectedOptionIds(questions: Question[], form: ConditionForm): number[] {
  const ids: number[] = [];
  for (const q of questions) {
    const v = form.controls[controlName(q)].value;
    if (Array.isArray(v)) ids.push(...v);
    else if (typeof v === 'number') ids.push(v);
  }
  return ids;
}
