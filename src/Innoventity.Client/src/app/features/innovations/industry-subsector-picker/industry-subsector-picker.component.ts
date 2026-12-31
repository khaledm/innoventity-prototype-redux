import { Component, EventEmitter, Input, OnInit, Output, computed, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatExpansionModule } from '@angular/material/expansion';
import { MatChipsModule } from '@angular/material/chips';
import { MatIconModule } from '@angular/material/icon';
import { MatButtonModule } from '@angular/material/button';
import { IndustriesService, IndustryNode, SubsectorLeaf, TaxonomyNodeSelection } from '../../../core/services/industries.service';

/**
 * Guided Subsector-selection picker (FR-011): supports both hierarchical drill-down
 * (Industry -> Supersector -> Sector -> Subsector) and a live client-side search that finds
 * leaf Subsectors by their own name or the name of any parent; either path resolves to a leaf-level selection.
 * Reused by the innovation create/edit form (T030), the discovery filter (T036),
 * and the actor affiliation profile (T039).
 */
@Component({
  selector: 'app-industry-subsector-picker',
  standalone: true,
  imports: [
    CommonModule,
    FormsModule,
    MatFormFieldModule,
    MatInputModule,
    MatExpansionModule,
    MatChipsModule,
    MatIconModule,
    MatButtonModule
  ],
  templateUrl: './industry-subsector-picker.component.html',
  styleUrl: './industry-subsector-picker.component.scss'
})
export class IndustrySubsectorPickerComponent implements OnInit {
  @Input() selectedIds: string[] = [];
  @Output() selectionChange = new EventEmitter<string[]>();

  /** When true, clicking any node at any level emits that single node via nodeSelected
   * instead of toggling a multi-leaf selection (FR-005 discovery filter). */
  @Input() filterMode = false;
  @Output() nodeSelected = new EventEmitter<TaxonomyNodeSelection>();

  tree = signal<IndustryNode[]>([]);
  searchTerm = signal('');
  loading = signal(true);
  loadFailed = signal(false);

  private leaves = computed(() => this.industriesService.flattenLeaves(this.tree()));

  filteredLeaves = computed(() => {
    const term = this.searchTerm().trim().toLowerCase();
    if (!term) {
      return [];
    }
    // The path holds the name at every level, so "engineering" finds the Subsectors of "Industrial Engineering".
    const matches = this.leaves().filter(leaf => leaf.path.toLowerCase().includes(term));
    const matchesOwnName = (leaf: SubsectorLeaf) => leaf.subsector.name.toLowerCase().includes(term);
    return [...matches.filter(matchesOwnName), ...matches.filter(leaf => !matchesOwnName(leaf))];
  });

  constructor(private industriesService: IndustriesService) {}

  async ngOnInit(): Promise<void> {
    await this.load();
  }

  async load(): Promise<void> {
    this.loading.set(true);
    this.loadFailed.set(false);
    try {
      this.tree.set(await this.industriesService.loadTree());
    } catch {
      this.loadFailed.set(true);
    }
    this.loading.set(false);
  }

  selectNode(node: TaxonomyNodeSelection): void {
    this.nodeSelected.emit({ id: node.id, name: node.name });
  }

  isSelected(subsectorId: string): boolean {
    return this.selectedIds.includes(subsectorId);
  }

  toggleSelection(subsectorId: string): void {
    const next = this.isSelected(subsectorId)
      ? this.selectedIds.filter(id => id !== subsectorId)
      : [...this.selectedIds, subsectorId];
    this.selectedIds = next;
    this.selectionChange.emit(next);
  }

  removeSelection(subsectorId: string): void {
    const next = this.selectedIds.filter(id => id !== subsectorId);
    this.selectedIds = next;
    this.selectionChange.emit(next);
  }

  onSearchInput(value: string): void {
    this.searchTerm.set(value);
  }

  selectedName(subsectorId: string): string {
    return this.leaves().find(l => l.subsector.id === subsectorId)?.subsector.name ?? subsectorId;
  }
}
