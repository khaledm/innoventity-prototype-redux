import { TestBed } from '@angular/core/testing';
import { HttpClientTestingModule, HttpTestingController } from '@angular/common/http/testing';
import { InnovationsService } from './innovations.service';
import { InnovationDetail, InnovationListResponse } from '../models/innovation.model';

describe('InnovationsService', () => {
  let service: InnovationsService;
  let httpMock: HttpTestingController;

  const mockInnovation: InnovationDetail = {
    id: 'test-id-123',
    ideaToken: 'INN-001',
    ownerId: 'owner-id',
    owner: {
      id: 'owner-id',
      firstName: 'Jane',
      lastName: 'Doe',
      displayName: 'Jane Doe',
      email: 'jane@example.com',
      actorType: 'IdeaGenerator'
    },
    ideaSummary: {
      title: 'Test Innovation',
      productType: 'Software',
      researchBackground: 'Background info',
      researchCategory: 'Engineering',
      iprStatus: 'Patent Pending'
    },
    product: {
      productDescription: 'A test product',
      technologyDescription: 'A test technology',
      productAdvantages: 'Advantage 1',
      developmentPhase: 'Prototype',
      developmentProcess: 'Agile',
      targetBeneficiaries: 'Enterprise users',
      productKeywords: 'AI, ML',
      advantageKeywords: 'speed, accuracy'
    },
    market: {
      targetMarket: 'Enterprise',
      targetCustomerBase: 'Large corps',
      targetCustomerType: 'B2B',
      relevantMarketSize: 1000000,
      potentialMarketSize: 5000000
    },
    collaborationRequirement: {
      partnersNeeded: 'Manufacturing'
    },
    status: 'Published',
    createdAt: '2024-01-01T00:00:00Z',
    submittedAt: '2024-01-15T00:00:00Z',
    targetSubsectors: [{ subsectorId: 'IND04-SS01-SC01-SB03', name: 'Software' }]
  };

  const mockListResponse: InnovationListResponse = {
    items: [
      {
        innovationId: 'item-id-1',
        ideaSummary: {
          title: 'Innovation One',
          productType: 'Hardware',
          researchCategory: 'Engineering'
        },
        status: 'Published',
        submittedAt: '2024-01-15T00:00:00Z',
        owner: { actorId: 'actor-1', firstName: 'Alice', lastName: 'Smith', displayName: 'Alice Smith' },
        targetSubsectors: ['Technology'],
        partnersNeeded: []
      }
    ],
    totalCount: 1,
    page: 1,
    pageSize: 20
  };

  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [HttpClientTestingModule],
      providers: [InnovationsService]
    });
    service = TestBed.inject(InnovationsService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('should be created', () => {
    expect(service).toBeTruthy();
  });

  it('should expose readonly signals', () => {
    expect(service.loading()).toBe(false);
    expect(service.error()).toBeNull();
    expect(service.currentInnovation()).toBeNull();
  });

  describe('listInnovations', () => {
    it('should GET /innovations with no params and return success', async () => {
      const listPromise = service.listInnovations();
      const req = httpMock.expectOne('/innovations');
      expect(req.request.method).toBe('GET');
      req.flush(mockListResponse);

      const result = await listPromise;
      expect(result.success).toBe(true);
      expect(result.data).toEqual(mockListResponse);
    });

    it('should append query params when provided', async () => {
      const listPromise = service.listInnovations({
        taxonomyNodeId: 'IND03',
        researchCategory: 'Engineering',
        page: 2,
        pageSize: 10
      });

      const req = httpMock.expectOne(r =>
        r.url === '/innovations' &&
        r.params.get('taxonomyNodeId') === 'IND03' &&
        r.params.get('researchCategory') === 'Engineering' &&
        r.params.get('page') === '2' &&
        r.params.get('pageSize') === '10'
      );
      expect(req.request.method).toBe('GET');
      req.flush(mockListResponse);

      const result = await listPromise;
      expect(result.success).toBe(true);
    });

    it('should return "Please log in" message on 401', async () => {
      const listPromise = service.listInnovations();
      httpMock.expectOne('/innovations').flush(
        {},
        { status: 401, statusText: 'Unauthorized' }
      );

      const result = await listPromise;
      expect(result.success).toBe(false);
      expect(result.error).toBe('Please log in to view innovations.');
    });

    it('should return generic error message on other failures', async () => {
      const listPromise = service.listInnovations();
      httpMock.expectOne('/innovations').flush(
        {},
        { status: 500, statusText: 'Server Error' }
      );

      const result = await listPromise;
      expect(result.success).toBe(false);
      expect(result.error).toBe('Failed to load innovations.');
    });
  });

  describe('getInnovationById', () => {
    it('should GET /innovations/:id, set signals, and return success', async () => {
      const getPromise = service.getInnovationById('test-id-123');

      expect(service.loading()).toBe(true);

      const req = httpMock.expectOne('/innovations/test-id-123');
      expect(req.request.method).toBe('GET');
      req.flush(mockInnovation);

      const result = await getPromise;
      expect(result.success).toBe(true);
      expect(result.data).toEqual(mockInnovation);
      expect(service.currentInnovation()).toEqual(mockInnovation);
      expect(service.loading()).toBe(false);
      expect(service.error()).toBeNull();
    });

    it('should set loading to true before request and false after', async () => {
      const getPromise = service.getInnovationById('test-id-123');
      expect(service.loading()).toBe(true);

      httpMock.expectOne('/innovations/test-id-123').flush(mockInnovation);

      await getPromise;
      expect(service.loading()).toBe(false);
    });

    it('should return "Innovation not found" on 404', async () => {
      const getPromise = service.getInnovationById('unknown-id');
      httpMock.expectOne('/innovations/unknown-id').flush(
        {},
        { status: 404, statusText: 'Not Found' }
      );

      const result = await getPromise;
      expect(result.success).toBe(false);
      expect(result.error).toBe('Innovation not found.');
      expect(service.error()).toBe('Innovation not found.');
      expect(service.loading()).toBe(false);
    });

    it('should return "Please log in" on 401', async () => {
      const getPromise = service.getInnovationById('test-id-123');
      httpMock.expectOne('/innovations/test-id-123').flush(
        {},
        { status: 401, statusText: 'Unauthorized' }
      );

      const result = await getPromise;
      expect(result.success).toBe(false);
      expect(result.error).toBe('Please log in to view this innovation.');
    });

    it('should return "no permission" message on 403', async () => {
      const getPromise = service.getInnovationById('test-id-123');
      httpMock.expectOne('/innovations/test-id-123').flush(
        {},
        { status: 403, statusText: 'Forbidden' }
      );

      const result = await getPromise;
      expect(result.success).toBe(false);
      expect(result.error).toBe('You do not have permission to view this innovation.');
    });

    it('should return generic error on other failures', async () => {
      const getPromise = service.getInnovationById('test-id-123');
      httpMock.expectOne('/innovations/test-id-123').flush(
        {},
        { status: 500, statusText: 'Server Error' }
      );

      const result = await getPromise;
      expect(result.success).toBe(false);
      expect(result.error).toBe('Failed to load innovation.');
    });
  });

  describe('clearError', () => {
    it('should reset the error signal to null', async () => {
      const getPromise = service.getInnovationById('unknown-id');
      httpMock.expectOne('/innovations/unknown-id').flush(
        {},
        { status: 404, statusText: 'Not Found' }
      );
      await getPromise;
      expect(service.error()).not.toBeNull();

      service.clearError();
      expect(service.error()).toBeNull();
    });
  });

  describe('createInnovation', () => {
    const request = {
      title: 'T', productType: 'P', researchCategory: 'Engineering', researchBackground: 'B',
      hasIPR: true, hasRightToUse: true, targetSubsectorIds: ['IND04-SS01-SC01-SB03']
    };

    it('should POST the request, including target Subsector IDs', async () => {
      const promise = service.createInnovation(request);
      const req = httpMock.expectOne('/innovations');
      expect(req.request.method).toBe('POST');
      expect(req.request.body.targetSubsectorIds).toEqual(['IND04-SS01-SC01-SB03']);
      const created = { innovationId: 'new-id', ideaToken: 't', status: 'Draft', createdAt: 'now', ownerId: 'o' };
      req.flush(created, { status: 201, statusText: 'Created' });

      expect(await promise).toEqual({ success: true, data: created });
    });

    it('should surface the first API validation message on 400', async () => {
      const promise = service.createInnovation(request);
      httpMock.expectOne('/innovations').flush(
        { errors: { TargetSubsectorIds: ['Unknown or disabled Subsector'] } },
        { status: 400, statusText: 'Bad Request' });

      expect(await promise).toEqual({ success: false, error: 'Unknown or disabled Subsector' });
    });

    it.each([
      [400, 'One or more fields are invalid.'],
      [401, 'Please log in to create an innovation.'],
      [403, 'Only Idea Generator actors can create innovations.'],
      [500, 'Failed to create innovation.']
    ])('should map status %i to a readable message', async (status, message) => {
      const promise = service.createInnovation(request);
      httpMock.expectOne('/innovations').flush({}, { status, statusText: 'Error' });

      expect(await promise).toEqual({ success: false, error: message });
    });
  });

  describe('updateInnovation', () => {
    it('should PUT the changes to the innovation', async () => {
      const promise = service.updateInnovation('id-1', { targetSubsectorIds: [] });
      const req = httpMock.expectOne('/innovations/id-1');
      expect(req.request.method).toBe('PUT');
      expect(req.request.body).toEqual({ targetSubsectorIds: [] });
      req.flush({ innovationId: 'id-1' });

      expect((await promise).success).toBe(true);
    });

    it.each([
      [400, 'One or more fields are invalid.'],
      [401, 'Please log in to update this innovation.'],
      [403, 'Only the innovation owner can update this innovation.'],
      [409, 'Only draft innovations can be edited.'],
      [500, 'Failed to update innovation.']
    ])('should map status %i to a readable message', async (status, message) => {
      const promise = service.updateInnovation('id-1', {});
      httpMock.expectOne('/innovations/id-1').flush({}, { status, statusText: 'Error' });

      expect(await promise).toEqual({ success: false, error: message });
    });
  });

  describe('submitInnovation', () => {
    it('should PATCH the submit endpoint and return the published state', async () => {
      const promise = service.submitInnovation('id-1');
      const req = httpMock.expectOne('/innovations/id-1/submit');
      expect(req.request.method).toBe('PATCH');
      const published = { innovationId: 'id-1', status: 'Published', submittedAt: '2026-12-28T00:00:00Z' };
      req.flush(published);

      expect(await promise).toEqual({ success: true, data: published });
    });

    it('should return every validation message on 400', async () => {
      const promise = service.submitInnovation('id-1');
      httpMock.expectOne('/innovations/id-1/submit').flush(
        {
          errors: {
            'market.TargetSubsectors': ['At least one target industry is required'],
            'product.ProductDescription': ['Product description is required']
          }
        },
        { status: 400, statusText: 'Bad Request' });

      expect(await promise).toEqual({
        success: false,
        error: 'This draft is not ready to submit yet.',
        validationErrors: ['At least one target industry is required', 'Product description is required']
      });
    });

    it('should cope with a 400 that carries no details', async () => {
      const promise = service.submitInnovation('id-1');
      httpMock.expectOne('/innovations/id-1/submit').flush(null, { status: 400, statusText: 'Bad Request' });

      expect((await promise).validationErrors).toEqual([]);
    });

    it.each([
      [401, 'Please log in to submit this innovation.'],
      [403, 'Only the innovation owner can submit this innovation.'],
      [409, 'This innovation is already published.'],
      [500, 'Failed to submit innovation.']
    ])('should map status %i to a readable message', async (status, message) => {
      const promise = service.submitInnovation('id-1');
      httpMock.expectOne('/innovations/id-1/submit').flush({}, { status, statusText: 'Error' });

      expect(await promise).toEqual({ success: false, error: message });
    });
  });

  describe('listMatchingInnovations', () => {
    it('should return the matches', async () => {
      const promise = service.listMatchingInnovations();
      httpMock.expectOne('/innovations/matching').flush([]);

      expect(await promise).toEqual({ success: true, data: [] });
    });

    it.each([
      [401, 'Please log in to view matching innovations.'],
      [500, 'Failed to load matching innovations.']
    ])('should map status %i to a readable message', async (status, message) => {
      const promise = service.listMatchingInnovations();
      httpMock.expectOne('/innovations/matching').flush({}, { status, statusText: 'Error' });

      expect(await promise).toEqual({ success: false, error: message });
    });
  });
});
