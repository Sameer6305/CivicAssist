import { splitCitations } from './assistant';

describe('splitCitations', () => {
  it('separates text from citation markers', () => {
    expect(splitCitations('Fixed in 72 hours [1][2]. Call us [3]')).toEqual([
      { text: 'Fixed in 72 hours ' },
      { marker: 1 },
      { marker: 2 },
      { text: '. Call us ' },
      { marker: 3 },
    ]);
  });

  it('returns plain text when there are no markers', () => {
    expect(splitCitations('No sources here.')).toEqual([{ text: 'No sources here.' }]);
  });
});
