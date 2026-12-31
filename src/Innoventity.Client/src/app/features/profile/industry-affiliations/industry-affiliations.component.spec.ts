import { Component, EventEmitter, Input, Output } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { IndustryAffiliationsComponent } from './industry-affiliations.component';
import { AuthService } from '../../../core/auth/auth.service';
import { ActorAffiliationsService } from '../../../core/services/actor-affiliations.service';
import { IndustrySubsectorPickerComponent } from '../../innovations/industry-subsector-picker/industry-subsector-picker.component';

@Component({ selector: 'app-industry-subsector-picker', standalone: true, template: '' })
class PickerStubComponent {
  @Input() selectedIds: string[] = [];
  @Input() filterMode = false;
  @Output() selectionChange = new EventEmitter<string[]>();
  @Output() nodeSelected = new EventEmitter<{ id: string; name: string }>();
}

describe('IndustryAffiliationsComponent', () => {
  let fixture: ComponentFixture<IndustryAffiliationsComponent>;
  let component: IndustryAffiliationsComponent;
  let actorType: string;
  const service = { getAffiliations: jest.fn(), updateAffiliations: jest.fn() };

  async function render(): Promise<void> {
    fixture = TestBed.createComponent(IndustryAffiliationsComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
    await new Promise(resolve => setTimeout(resolve));
    fixture.detectChanges();
  }

  const picker = () => fixture.debugElement.query(By.directive(PickerStubComponent));

  beforeEach(async () => {
    jest.resetAllMocks();
    actorType = 'RD';
    await TestBed.configureTestingModule({
      imports: [IndustryAffiliationsComponent],
      providers: [
        provideNoopAnimations(),
        { provide: ActorAffiliationsService, useValue: service },
        { provide: AuthService, useValue: { currentUser: () => ({ actorType }) } }
      ]
    })
      .overrideComponent(IndustryAffiliationsComponent, {
        remove: { imports: [IndustrySubsectorPickerComponent] },
        add: { imports: [PickerStubComponent] }
      })
      .compileComponents();
  });

  it('should load current affiliations, then save a changed selection', async () => {
    service.getAffiliations.mockResolvedValue({ success: true, data: [{ subsectorId: 'S1', name: 'Software' }] });
    service.updateAffiliations.mockResolvedValue({ success: true, data: [] });
    await render();
    expect(picker().componentInstance.selectedIds).toEqual(['S1']);

    picker().componentInstance.selectionChange.emit(['S1', 'S2']);
    fixture.nativeElement.querySelector('mat-card-actions button').click();
    await new Promise(resolve => setTimeout(resolve));
    fixture.detectChanges();

    expect(service.updateAffiliations).toHaveBeenCalledWith(['S1', 'S2']);
    expect(fixture.nativeElement.textContent).toContain('Affiliations saved.');

    picker().componentInstance.selectionChange.emit([]);
    expect(component.saved()).toBe(false);
  });

  it('should show a save failure', async () => {
    service.getAffiliations.mockResolvedValue({ success: true, data: [] });
    service.updateAffiliations.mockResolvedValue({ success: false, error: 'Nope' });
    await render();

    await component.save();
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).toContain('Nope');
    expect(component.saved()).toBe(false);
  });

  it('should not let a failed load be saved over the stored affiliations', async () => {
    service.getAffiliations.mockResolvedValue({ success: false, error: 'Failed to load industry affiliations.' });
    await render();

    expect(fixture.nativeElement.textContent).toContain('Failed to load industry affiliations.');
    expect(picker()).toBeNull();
    expect(fixture.nativeElement.querySelector('mat-card-actions')).toBeNull();
  });

  it('should explain rather than call the API for ineligible actors', async () => {
    actorType = 'Investor';
    await render();

    expect(fixture.nativeElement.textContent).toContain('only available to Manufacturing');
    expect(picker()).toBeNull();
    expect(service.getAffiliations).not.toHaveBeenCalled();
  });
});
