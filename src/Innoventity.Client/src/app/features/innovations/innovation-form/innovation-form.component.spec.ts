import { Component, EventEmitter, Input, Output } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { ActivatedRoute, Router } from '@angular/router';
import { InnovationFormComponent } from './innovation-form.component';
import { IndustrySubsectorPickerComponent } from '../industry-subsector-picker/industry-subsector-picker.component';
import { InnovationsService } from '../../../core/services/innovations.service';

@Component({ selector: 'app-industry-subsector-picker', standalone: true, template: '' })
class PickerStubComponent {
  @Input() selectedIds: string[] = [];
  @Input() filterMode = false;
  @Output() selectionChange = new EventEmitter<string[]>();
  @Output() nodeSelected = new EventEmitter<{ id: string; name: string }>();
}

describe('InnovationFormComponent', () => {
  let fixture: ComponentFixture<InnovationFormComponent>;
  let component: InnovationFormComponent;
  let routeId: string | null;
  const service = { getInnovationById: jest.fn(), createInnovation: jest.fn(), updateInnovation: jest.fn() };
  const router = { navigate: jest.fn() };

  const draft = {
    id: 'id-1',
    ideaSummary: { title: 'Draft', productType: 'P', researchCategory: 'Management', researchBackground: 'B' },
    product: { productDescription: 'PD', technologyDescription: 'TD', targetBeneficiaries: 'TB' },
    market: { targetMarket: 'TM', targetCustomerType: 'B2C', relevantMarketSize: 1, potentialMarketSize: null },
    collaborationRequirement: { partnersNeeded: 'RD,Investor' },
    targetSubsectors: [{ subsectorId: 'S1', name: 'Software' }]
  };

  async function render(id: string | null): Promise<void> {
    routeId = id;
    fixture = TestBed.createComponent(InnovationFormComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
    await new Promise(resolve => setTimeout(resolve));
    fixture.detectChanges();
  }

  const picker = () => fixture.debugElement.query(By.directive(PickerStubComponent));
  const saveButton = (): HTMLButtonElement => fixture.nativeElement.querySelector('mat-card-actions button');

  beforeEach(async () => {
    jest.resetAllMocks();
    await TestBed.configureTestingModule({
      imports: [InnovationFormComponent],
      providers: [
        provideNoopAnimations(),
        { provide: InnovationsService, useValue: service },
        { provide: Router, useValue: router },
        { provide: ActivatedRoute, useFactory: () => ({ snapshot: { paramMap: { get: () => routeId } } }) }
      ]
    })
      .overrideComponent(InnovationFormComponent, {
        remove: { imports: [IndustrySubsectorPickerComponent] },
        add: { imports: [PickerStubComponent] }
      })
      .compileComponents();
  });

  it('should create an innovation with the picked Subsectors and open it', async () => {
    service.createInnovation.mockResolvedValue({ success: true, data: { innovationId: 'new-id' } });
    await render(null);
    component.title = 'New';
    component.partnersNeeded = ['Manufacturing'];
    picker().componentInstance.selectionChange.emit(['S1', 'S2']);

    saveButton().click();
    await new Promise(resolve => setTimeout(resolve));

    expect(service.createInnovation).toHaveBeenCalledWith(
      expect.objectContaining({
        title: 'New', targetSubsectorIds: ['S1', 'S2'], partnersNeeded: ['Manufacturing'], relevantMarketSize: undefined
      }));
    expect(router.navigate).toHaveBeenCalledWith(['/innovations', 'new-id']);
  });

  it('should show the API error and stay on the form when creation fails', async () => {
    service.createInnovation.mockResolvedValue({ success: false, error: 'Title is required' });
    await render(null);

    await component.save();
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).toContain('Title is required');
    expect(component.saving()).toBe(false);
    expect(router.navigate).not.toHaveBeenCalled();
  });

  it('should prefill an existing draft and save the edit', async () => {
    service.getInnovationById.mockResolvedValue({ success: true, data: draft });
    service.updateInnovation.mockResolvedValue({ success: true });
    await render('id-1');
    expect(picker().componentInstance.selectedIds).toEqual(['S1']);
    expect(component.partnersNeeded).toEqual(['RD', 'Investor']);

    picker().componentInstance.selectionChange.emit(['S2']);
    await component.save();

    expect(service.updateInnovation).toHaveBeenCalledWith('id-1',
      expect.objectContaining({
        title: 'Draft', targetCustomerType: 'B2C', targetSubsectorIds: ['S2'], partnersNeeded: ['RD', 'Investor']
      }));
    expect(router.navigate).toHaveBeenCalledWith(['/innovations', 'id-1']);
  });

  it.each(['relevantMarketSize', 'potentialMarketSize'] as const)(
    'should send null, not leave the field out, when the owner empties %s', async field => {
      service.getInnovationById.mockResolvedValue({
        success: true,
        data: { ...draft, market: { ...draft.market, relevantMarketSize: 1, potentialMarketSize: 2 } }
      });
      service.updateInnovation.mockResolvedValue({ success: true });
      await render('id-1');
      await fixture.whenStable();

      const input: HTMLInputElement = fixture.nativeElement.querySelector(`input[name="${field}"]`);
      expect(input.value).not.toBe('');
      input.value = '';
      input.dispatchEvent(new Event('input'));
      await component.save();

      expect(service.updateInnovation).toHaveBeenCalledWith('id-1',
        expect.objectContaining({ relevantMarketSize: 1, potentialMarketSize: 2, [field]: null }));
    });

  it('should start with no partners selected when the draft names none', async () => {
    service.getInnovationById.mockResolvedValue(
      { success: true, data: { ...draft, collaborationRequirement: { partnersNeeded: null } } });
    await render('id-1');

    expect(component.partnersNeeded).toEqual([]);
  });

  it('should show the API error when an edit fails', async () => {
    service.getInnovationById.mockResolvedValue({ success: true, data: draft });
    service.updateInnovation.mockResolvedValue({ success: false, error: 'Only draft innovations can be edited.' });
    await render('id-1');

    await component.save();

    expect(component.error()).toBe('Only draft innovations can be edited.');
    expect(router.navigate).not.toHaveBeenCalled();
  });

  it('should not offer a savable blank form when the draft fails to load', async () => {
    service.getInnovationById.mockResolvedValue({ success: false, error: 'Innovation not found.' });
    await render('id-1');

    expect(fixture.nativeElement.textContent).toContain('Innovation not found.');
    expect(picker()).toBeNull();
    expect(saveButton().disabled).toBe(true);
  });

  it('should return to the list on cancel', async () => {
    await render(null);
    component.cancel();
    expect(router.navigate).toHaveBeenCalledWith(['/innovations']);
  });
});
