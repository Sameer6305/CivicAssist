import { HttpErrorResponse } from '@angular/common/http';
import { GraphQLRequestError } from './graphql.service';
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

  it('uses GraphQL error messages', () => {
    const err = new GraphQLRequestError([{ message: 'The maximum allowed items per page were exceeded.' }]);
    expect(problemMessage(err)).toBe('The maximum allowed items per page were exceeded.');
  });

  it('maps GraphQL authorization errors to a friendly message', () => {
    const err = new GraphQLRequestError([{ message: 'not authorized', extensions: { code: 'AUTH_NOT_AUTHORIZED' } }]);
    expect(problemMessage(err)).toBe('You do not have permission to view this data.');
  });

  it('falls back to a generic message', () => {
    expect(problemMessage(new Error('boom'))).toBe('Something went wrong. Please try again.');
  });
});
