import { HttpErrorResponse } from '@angular/common/http';
import { problemMessage } from './notify.service';

describe('problemMessage', () => {
  it('joins validation errors from a ValidationProblemDetails body', () => {
    const err = new HttpErrorResponse({
      status: 400,
      error: { title: 'One or more validation errors occurred.', errors: { Title: ['Too short.'], Location: ['Required.'] } },
    });
    expect(problemMessage(err)).toBe('Too short. Required.');
  });

  it('prefers detail over title', () => {
    const err = new HttpErrorResponse({ status: 409, error: { title: 'Conflict', detail: 'Already closed.' } });
    expect(problemMessage(err)).toBe('Already closed.');
  });

  it('explains a network failure', () => {
    expect(problemMessage(new HttpErrorResponse({ status: 0 }))).toContain('Cannot reach the server');
  });

  it('falls back to a generic message', () => {
    expect(problemMessage(new Error('boom'))).toBe('Something went wrong. Please try again.');
  });
});
