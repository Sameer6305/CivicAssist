import { buildVariables, buildWhere, StaffRequestQuery } from './requests-graphql';

const base: StaffRequestQuery = {
  status: null,
  departmentId: null,
  priority: null,
  search: '',
  sort: null,
  pageSize: 20,
  cursor: null,
};

describe('requests GraphQL variables', () => {
  it('sends no filter when nothing is selected', () => {
    expect(buildWhere(base)).toBeNull();
  });

  it('combines filters with AND and searches title or location', () => {
    expect(buildWhere({ ...base, status: 'Open', departmentId: 3, search: ' pothole ' })).toEqual({
      and: [
        { status: { eq: 'Open' } },
        { departmentId: { eq: 3 } },
        { or: [{ title: { contains: 'pothole' } }, { location: { contains: 'pothole' } }] },
      ],
    });
  });

  it('pages forward with first/after and backward with last/before', () => {
    expect(buildVariables({ ...base, cursor: { after: 'Mg==' } })).toMatchObject({ first: 20, after: 'Mg==' });
    expect(buildVariables({ ...base, cursor: { before: 'Mw==' } })).toMatchObject({ last: 20, before: 'Mw==' });
    expect(buildVariables(base)).toMatchObject({ first: 20, after: null });
  });

  it('maps sort state to a Hot Chocolate order input', () => {
    expect(buildVariables({ ...base, sort: { field: 'createdAt', direction: 'ASC' } })['order']).toEqual([
      { createdAt: 'ASC' },
    ]);
    expect(buildVariables(base)['order']).toBeNull();
  });
});
