import { Question } from './api.models';
import { buildConditionForm, controlName, selectedOptionIds } from './condition-form';

const questions: Question[] = [
  { id: 1, code: 'screen', text: 'Screen?', helpText: null, category: 'Screen', selectionType: 'Single', showWhenOptionId: null, modelKeywords: null, isRequired: true,
    options: [{ id: 10, code: 'a', label: 'A', description: null }, { id: 11, code: 'b', label: 'B', description: null }] },
  { id: 2, code: 'issues', text: 'Issues?', helpText: null, category: 'Functionality', selectionType: 'Multiple', showWhenOptionId: null, modelKeywords: null, isRequired: false,
    options: [{ id: 20, code: 'x', label: 'X', description: null }, { id: 21, code: 'y', label: 'Y', description: null }] },
];

describe('condition form', () => {
  it('never blocks the customer: every question may be skipped', () => {
    const form = buildConditionForm(questions);
    expect(form.valid).toBe(true);
    expect(selectedOptionIds(questions, form)).toEqual([]);
    form.controls[controlName(questions[0])].setValue(10);
    expect(selectedOptionIds(questions, form)).toEqual([10]);
  });

  it('treats multiple-choice questions as optional and starting empty', () => {
    expect(buildConditionForm(questions).controls['q2'].value).toEqual([]);
  });

  it('flattens answers into the option id list the API expects', () => {
    const form = buildConditionForm(questions);
    form.controls['q1'].setValue(11);
    form.controls['q2'].setValue([20, 21]);
    expect(selectedOptionIds(questions, form)).toEqual([11, 20, 21]);
  });

  it('skips unanswered optional questions', () => {
    const form = buildConditionForm(questions);
    form.controls['q1'].setValue(10);
    expect(selectedOptionIds(questions, form)).toEqual([10]);
  });
});
