import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { IndustrySubsectorPickerComponent } from './industry-subsector-picker.component';
import { IndustriesService, IndustryNode, TaxonomyNodeSelection } from '../../../core/services/industries.service';

const SOFTWARE = 'IND04-SS01-SC01-SB03';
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

describe('IndustrySubsectorPickerComponent', () => {
  let fixture: ComponentFixture<IndustrySubsectorPickerComponent>;
  let component: IndustrySubsectorPickerComponent;
  let loadTree: jest.SpyInstance;

  beforeEach(async () => {
    const service = new IndustriesService(null as never);
    loadTree = jest.spyOn(service, 'loadTree').mockResolvedValue(TREE);
    await TestBed.configureTestingModule({
      imports: [IndustrySubsectorPickerComponent],
      providers: [provideNoopAnimations(), { provide: IndustriesService, useValue: service }]
    }).compileComponents();
    fixture = TestBed.createComponent(IndustrySubsectorPickerComponent);
    component = fixture.componentInstance;
  });

  async function render(): Promise<void> {
    fixture.detectChanges();
    await new Promise(resolve => setTimeout(resolve));
    fixture.detectChanges();
  }

  function search(term: string): void {
    const input: HTMLInputElement = fixture.nativeElement.querySelector('input');
    input.value = term;
    input.dispatchEvent(new Event('input'));
    fixture.detectChanges();
  }

  function button(text: string): HTMLButtonElement {
    const match = Array.from<HTMLButtonElement>(fixture.nativeElement.querySelectorAll('button'))
      .find(b => b.textContent?.includes(text));
    if (!match) throw new Error(`No button containing "${text}"`);
    return match;
  }

  it('should select a leaf through the drill-down', async () => {
    await render();
    const emitted: string[][] = [];
    component.selectionChange.subscribe(ids => emitted.push(ids));

    button('Internet').click();
    button('Exploration & Production').click();

    expect(emitted.at(-1)).toEqual(['IND04-SS01-SC01-SB02', 'IND01-SS01-SC01-SB01']);
  });

  it('should find leaves by the name of a parent, whatever its level', async () => {
    await render();
    const names = () => Array.from<HTMLElement>(fixture.nativeElement.querySelectorAll('.result-name')).map(n => n.textContent);

    search('computer serv');
    expect(names()).toEqual(['Internet', 'Software']);
    search('energy');
    expect(names()).toEqual(['Exploration & Production']);
    search('oil');
    expect(names()).toEqual(['Exploration & Production']);
  });

  it('should find a leaf by case-insensitive name search, list it before parent matches and show its path', async () => {
    await render();
    const emitted: string[][] = [];
    component.selectionChange.subscribe(ids => emitted.push(ids));

    search('SOFTW');
    const rows = fixture.nativeElement.querySelectorAll('.result-row');
    expect(rows).toHaveLength(2);
    expect(rows[0].textContent).toContain('Technology > Tech > Software & Computer Services > Software');
    rows[0].click();

    expect(emitted).toEqual([[SOFTWARE]]);
  });

  it('should say so when a search matches nothing', async () => {
    await render();
    search('zzz');
    expect(fixture.nativeElement.textContent).toContain('No matching Subsectors.');
  });

  it('should show selected leaves by name and deselect on toggle or chip removal', async () => {
    component.selectedIds = [SOFTWARE, 'IND04-SS01-SC01-SB02'];
    await render();
    const chips = fixture.nativeElement.querySelector('mat-chip-set');
    expect(chips.textContent).toContain('Software');

    component.toggleSelection('IND04-SS01-SC01-SB02');
    expect(component.selectedIds).toEqual([SOFTWARE]);
    fixture.nativeElement.querySelector('[aria-label="Remove Software"]').click();
    expect(component.selectedIds).toEqual([]);
  });

  it('should fall back to the ID for a selection missing from the tree (e.g. since disabled)', async () => {
    await render();
    expect(component.selectedName('GONE')).toBe('GONE');
  });

  it('should emit single nodes from any level in filter mode without changing the selection', async () => {
    component.filterMode = true;
    await render();
    const emitted: TaxonomyNodeSelection[] = [];
    component.nodeSelected.subscribe(n => emitted.push(n));

    button('Filter by all of "Technology"').click();
    button('Filter by all of "Tech"').click();
    button('Filter by all of "Software & Computer Services"').click();
    button('Internet').click();
    search('software');
    button('Software').click();

    expect(emitted).toEqual([
      { id: 'IND04', name: 'Technology' },
      { id: 'IND04-SS01', name: 'Tech' },
      { id: 'IND04-SS01-SC01', name: 'Software & Computer Services' },
      { id: 'IND04-SS01-SC01-SB02', name: 'Internet' },
      { id: SOFTWARE, name: 'Software' }
    ]);
    expect(component.selectedIds).toEqual([]);
  });

  it('should offer a retry when the taxonomy fails to load', async () => {
    loadTree.mockImplementationOnce(async () => { throw new Error('offline'); });
    await render();
    expect(fixture.nativeElement.textContent).toContain('could not be loaded');

    button('Try again').click();
    await render();
    expect(fixture.nativeElement.textContent).toContain('Technology');
    expect(fixture.nativeElement.textContent).not.toContain('could not be loaded');
  });
});
