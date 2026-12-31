import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ActorAffiliationsService, isEligibleForIndustryAffiliation } from './actor-affiliations.service';
import { ActorType } from '../models/user.model';

const URL = '/actors/me/industry-affiliations';

describe('ActorAffiliationsService', () => {
  let service: ActorAffiliationsService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    service = TestBed.inject(ActorAffiliationsService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpMock.verify());

  it('should return the current affiliations', async () => {
    const promise = service.getAffiliations();
    httpMock.expectOne(URL).flush([{ subsectorId: 'S1', name: 'Software' }]);

    expect(await promise).toEqual({ success: true, data: [{ subsectorId: 'S1', name: 'Software' }] });
  });

  it('should PUT the full replacement set', async () => {
    const promise = service.updateAffiliations(['S1']);
    const req = httpMock.expectOne(URL);
    expect(req.request.method).toBe('PUT');
    expect(req.request.body).toEqual({ subsectorIds: ['S1'] });
    req.flush([{ subsectorId: 'S1', name: 'Software' }]);

    expect((await promise).success).toBe(true);
  });

  it.each([
    [400, 'One or more selected Subsectors are invalid or disabled.'],
    [401, 'Please log in to manage your industry affiliations.'],
    [403, 'Industry affiliations are only available to Manufacturing, Sales & Marketing, and R&D actors.'],
    [500, 'Failed to update industry affiliations.']
  ])('should map update status %i to a readable message', async (status, message) => {
    const promise = service.updateAffiliations(['S1']);
    httpMock.expectOne(URL).flush({}, { status, statusText: 'Error' });

    expect(await promise).toEqual({ success: false, error: message });
  });

  it('should report a failed load as a load failure', async () => {
    const promise = service.getAffiliations();
    httpMock.expectOne(URL).flush({}, { status: 500, statusText: 'Error' });

    expect(await promise).toEqual({ success: false, error: 'Failed to load industry affiliations.' });
  });
});

describe('isEligibleForIndustryAffiliation', () => {
  it.each([
    [ActorType.Manufacturing, true], [ActorType.SalesMarketing, true], [ActorType.RD, true],
    [ActorType.IdeaGenerator, false], [ActorType.Investor, false]
  ])('%s -> %s', (actorType, expected) => {
    expect(isEligibleForIndustryAffiliation({ actorId: '1', fullName: 'x', actorType })).toBe(expected);
  });

  it('should reject a missing user', () => {
    expect(isEligibleForIndustryAffiliation(null)).toBe(false);
  });
});
