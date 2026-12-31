import { Component, OnInit, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { MatCardModule } from '@angular/material/card';
import { MatButtonModule } from '@angular/material/button';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { ActorAffiliationsService, isEligibleForIndustryAffiliation } from '../../../core/services/actor-affiliations.service';
import { AuthService } from '../../../core/auth/auth.service';
import { IndustrySubsectorPickerComponent } from '../../innovations/industry-subsector-picker/industry-subsector-picker.component';

/**
 * Partner actor profile view for declaring Subsector affiliations (FR-006, FR-007).
 * No actor-profile feature existed in the client before this task.
 */
@Component({
  selector: 'app-industry-affiliations',
  standalone: true,
  imports: [CommonModule, MatCardModule, MatButtonModule, MatProgressSpinnerModule, IndustrySubsectorPickerComponent],
  templateUrl: './industry-affiliations.component.html',
  styleUrl: './industry-affiliations.component.scss'
})
export class IndustryAffiliationsComponent implements OnInit {
  loading = signal(true);
  saving = signal(false);
  /** Saving replaces the whole set, so it must not be possible before the current set has loaded. */
  loadFailed = signal(false);
  error = signal<string | null>(null);
  saved = signal(false);
  selectedIds: string[] = [];

  constructor(
    private affiliationsService: ActorAffiliationsService,
    private authService: AuthService
  ) {}

  isEligible(): boolean {
    return isEligibleForIndustryAffiliation(this.authService.currentUser());
  }

  async ngOnInit(): Promise<void> {
    if (!this.isEligible()) {
      this.loading.set(false);
      return;
    }

    const result = await this.affiliationsService.getAffiliations();
    if (result.success && result.data) {
      this.selectedIds = result.data.map(a => a.subsectorId);
    } else {
      this.error.set(result.error ?? 'Failed to load affiliations.');
      this.loadFailed.set(true);
    }
    this.loading.set(false);
  }

  onSelectionChange(ids: string[]): void {
    this.selectedIds = ids;
    this.saved.set(false);
  }

  async save(): Promise<void> {
    this.saving.set(true);
    this.error.set(null);

    const result = await this.affiliationsService.updateAffiliations(this.selectedIds);

    this.saving.set(false);
    if (result.success) {
      this.saved.set(true);
    } else {
      this.error.set(result.error ?? 'Failed to save affiliations.');
    }
  }
}
