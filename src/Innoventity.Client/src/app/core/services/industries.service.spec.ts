import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { IndustriesService, IndustryNode } from './industries.service';

const TREE: IndustryNode[] = [
  {
    id: 'IND01', name: 'Oil & Gas', superSectors: [
      { id: 'IND01-SS01', name: 'Energy', sectors: [
        { id: 'IND01-SS01-SC01', name: 'Producers', subsectors: [
          { id: 'IND01-SS01-SC01-SB01', name: 'Exploration & Production' }
        ] }
      ] }
    ]
  },
  {
    id: 'IND04', name: 'Technology', superSectors: [
      { id: 'IND04-SS01', name: 'Tech', sectors: [
        { id: 'IND04-SS01-SC01', name: 'Software & Computer Services', subsectors: [
          { id: 'IND04-SS01-SC01-SB02', name: 'Internet' },
          { id: 'IND04-SS01-SC01-SB03', name: 'Software' }
        ] }
      ] }
    ]
  }
];

describe('IndustriesService', () => {
  let service: IndustriesService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    service = TestBed.inject(IndustriesService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpMock.verify());

  it('should fetch the tree once and serve later calls from the cache', async () => {
    const first = service.loadTree();
    httpMock.expectOne('/industries').flush(TREE);
    expect(await first).toEqual(TREE);

    expect(await service.loadTree()).toEqual(TREE);
    httpMock.expectNone('/industries');
    expect(service.tree()).toEqual(TREE);
  });

  it('should not cache a failed load', async () => {
    const failed = service.loadTree();
    httpMock.expectOne('/industries').flush(null, { status: 500, statusText: 'Error' });
    await expect(failed).rejects.toBeTruthy();

    const retry = service.loadTree();
    httpMock.expectOne('/industries').flush(TREE);
    expect(await retry).toEqual(TREE);
  });

  it('should flatten every leaf with its full ancestor path', () => {
    const leaves = service.flattenLeaves(TREE);

    expect(leaves).toHaveLength(3);
    expect(leaves[2]).toEqual({
      subsector: { id: 'IND04-SS01-SC01-SB03', name: 'Software' },
      path: 'Technology > Tech > Software & Computer Services > Software'
    });
  });
});
