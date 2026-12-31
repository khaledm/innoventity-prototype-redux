import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { Router } from '@angular/router';
import { MatchingInnovationsComponent } from './matching-innovations.component';
import { AuthService } from '../../../core/auth/auth.service';
import { ActorAffiliationsService } from '../../../core/services/actor-affiliations.service';
import { InnovationsService } from '../../../core/services/innovations.service';

describe('MatchingInnovationsComponent', () => {
  let fixture: ComponentFixture<MatchingInnovationsComponent>;
  let actorType: string;
  const innovations = { listMatchingInnovations: jest.fn() };
  const affiliations = { getAffiliations: jest.fn() };
  const router = { navigate: jest.fn() };

  async function render(): Promise<string> {
    fixture = TestBed.createComponent(MatchingInnovationsComponent);
    fixture.detectChanges();
    await new Promise(resolve => setTimeout(resolve));
    fixture.detectChanges();
    return fixture.nativeElement.textContent;
  }

  beforeEach(async () => {
    jest.resetAllMocks();
    actorType = 'Manufacturing';
    affiliations.getAffiliations.mockResolvedValue({ success: true, data: [{ subsectorId: 'S1', name: 'Software' }] });
    await TestBed.configureTestingModule({
      imports: [MatchingInnovationsComponent],
      providers: [
        provideNoopAnimations(),
        { provide: InnovationsService, useValue: innovations },
        { provide: ActorAffiliationsService, useValue: affiliations },
        { provide: AuthService, useValue: { currentUser: () => ({ actorType }) } },
        { provide: Router, useValue: router }
      ]
    }).compileComponents();
  });

  it('should list matches and open one', async () => {
    innovations.listMatchingInnovations.mockResolvedValue({
      success: true,
      data: [{ innovationId: 'i1', title: 'Smart Grid', productType: 'Hardware', submittedAt: null,
        ownerDisplayName: 'Alice Smith', targetSubsectors: ['Software'] }]
    });
    const text = await render();

    expect(text).toContain('Smart Grid');
    expect(text).toContain('Alice Smith');
    expect(text).toContain('Software');
    fixture.nativeElement.querySelector('mat-card-actions button').click();
    expect(router.navigate).toHaveBeenCalledWith(['/innovations', 'i1']);
  });

  it('should ask for affiliations first when none are declared', async () => {
    affiliations.getAffiliations.mockResolvedValue({ success: true, data: [] });
    expect(await render()).toContain('Declare Your Affiliations First');

    expect(innovations.listMatchingInnovations).not.toHaveBeenCalled();
    fixture.nativeElement.querySelector('button').click();
    expect(router.navigate).toHaveBeenCalledWith(['/profile/industry-affiliations']);
  });

  it('should distinguish no matches from no affiliations', async () => {
    innovations.listMatchingInnovations.mockResolvedValue({ success: true, data: [] });
    expect(await render()).toContain('No Matching Innovations');
  });

  it('should show affiliation and matching load failures', async () => {
    innovations.listMatchingInnovations.mockResolvedValue({ success: false, error: 'Matching down' });
    expect(await render()).toContain('Matching down');

    affiliations.getAffiliations.mockResolvedValue({ success: false, error: 'Affiliations down' });
    expect(await render()).toContain('Affiliations down');
  });

  it('should explain rather than call the API for ineligible actors', async () => {
    actorType = 'IdeaGenerator';
    expect(await render()).toContain('only available to Manufacturing');
    expect(affiliations.getAffiliations).not.toHaveBeenCalled();
  });
});
