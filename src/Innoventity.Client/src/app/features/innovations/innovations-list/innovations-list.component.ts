import { Component, OnInit, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { Router } from '@angular/router';
import { MatCardModule } from '@angular/material/card';
import { MatButtonModule } from '@angular/material/button';
import { MatChipsModule } from '@angular/material/chips';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatIconModule } from '@angular/material/icon';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { InnovationsService } from '../../../core/services/innovations.service';
import { InnovationListItem } from '../../../core/models/innovation.model';
import { TaxonomyNodeSelection } from '../../../core/services/industries.service';
import { IndustrySubsectorPickerComponent } from '../industry-subsector-picker/industry-subsector-picker.component';

@Component({
  selector: 'app-innovations-list',
  standalone: true,
  imports: [
    CommonModule,
    MatCardModule,
    MatButtonModule,
    MatChipsModule,
    MatProgressSpinnerModule,
    MatIconModule,
    MatPaginatorModule,
    IndustrySubsectorPickerComponent
  ],
  templateUrl: './innovations-list.component.html',
  styleUrl: './innovations-list.component.scss'
})
export class InnovationsListComponent implements OnInit {
  innovations = signal<InnovationListItem[]>([]);
  totalCount = signal(0);
  loading = signal(true);
  error = signal<string | null>(null);
  activeFilter = signal<TaxonomyNodeSelection | null>(null);
  showFilterPicker = signal(false);

  readonly pageSize = 20;
  /** 1-based, like the API's page parameter. */
  page = signal(1);
  private latestRequest = 0;

  constructor(
    private innovationsService: InnovationsService,
    private router: Router
  ) {}

  async ngOnInit(): Promise<void> {
    await this.load();
  }

  private async applyFilter(filter: TaxonomyNodeSelection | null): Promise<void> {
    this.activeFilter.set(filter);
    this.page.set(1);
    await this.reload();
  }

  private async reload(): Promise<void> {
    this.loading.set(true);
    this.error.set(null);
    await this.load();
  }

  private async load(): Promise<void> {
    const request = ++this.latestRequest;
    const result = await this.innovationsService.listInnovations({
      taxonomyNodeId: this.activeFilter()?.id,
      page: this.page(),
      pageSize: this.pageSize
    });

    // The filter or page changed while this request was in flight; the newer request owns the view.
    if (request !== this.latestRequest) {
      return;
    }

    if (result.success && result.data) {
      this.innovations.set(result.data.items);
      this.totalCount.set(result.data.totalCount);
    } else {
      this.error.set(result.error ?? 'Failed to load innovations.');
    }

    this.loading.set(false);
  }

  async onFilterNodeSelected(node: TaxonomyNodeSelection): Promise<void> {
    this.showFilterPicker.set(false);
    await this.applyFilter(node);
  }

  async clearFilter(): Promise<void> {
    await this.applyFilter(null);
  }

  /** Loads another page of the same results; the active filter stays in force. */
  async onPageChange(event: PageEvent): Promise<void> {
    this.page.set(event.pageIndex + 1);
    await this.reload();
  }

  viewDetail(innovationId: string): void {
    this.router.navigate(['/innovations', innovationId]);
  }
}
