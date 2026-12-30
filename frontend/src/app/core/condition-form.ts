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

/** Follow-up questions appear only while the answer they depend on is chosen. */
export function visibleQuestions<T extends { id: number; showWhenOptionId: number | null; options: { id: number }[] }>(questions: T[], chosen: number[]): T[] {
  const shown = new Set(questions.filter(q => q.showWhenOptionId === null || q.showWhenOptionId === undefined).map(q => q.id));
  let grew = true;
  while (grew) {
    grew = false;
    for (const q of questions) {
      const parent = q.showWhenOptionId;
      if (shown.has(q.id) || parent === null || parent === undefined || !chosen.includes(parent)) continue;
      if (questions.some(p => shown.has(p.id) && p.options.some(o => o.id === parent))) { shown.add(q.id); grew = true; }
    }
  }
  return questions.filter(q => shown.has(q.id));
}

/** Flatten the form value into the list of chosen option ids the API expects. */
export function selectedOptionIds(questions: Question[], form: ConditionForm): number[] {
  const ids: number[] = [];
  for (const q of questions) {
    const v = form.controls[controlName(q)].value;
    if (Array.isArray(v)) ids.push(...v);
    else if (typeof v === 'number') ids.push(v);
  }
  const shown = new Set(visibleQuestions(questions, ids).flatMap(q => q.options.map(o => o.id)));
  return ids.filter(id => shown.has(id));
}
