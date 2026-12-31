import { Component, OnInit, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { ActivatedRoute, Router } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { MatCardModule } from '@angular/material/card';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatButtonModule } from '@angular/material/button';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { IndustrySubsectorPickerComponent } from '../industry-subsector-picker/industry-subsector-picker.component';
import { PARTNER_TYPES } from '../../../core/models/innovation.model';
import { InnovationsService } from '../../../core/services/innovations.service';

/**
 * Minimal innovation create/edit form (no such form existed in the client before
 * this feature) hosting the guided Subsector picker (FR-011, T029) for target-Subsector
 * selection on creation (spec.md US1) and on subsequent edits of a Draft innovation.
 */
@Component({
  selector: 'app-innovation-form',
  standalone: true,
  imports: [
    CommonModule,
    FormsModule,
    MatCardModule,
    MatFormFieldModule,
    MatInputModule,
    MatSelectModule,
    MatCheckboxModule,
    MatButtonModule,
    MatProgressSpinnerModule,
    IndustrySubsectorPickerComponent
  ],
  templateUrl: './innovation-form.component.html',
  styleUrl: './innovation-form.component.scss'
})
export class InnovationFormComponent implements OnInit {
  innovationId: string | null = null;
  loading = signal(false);
  saving = signal(false);
  /** An edit whose draft never loaded must not be savable: it would overwrite the draft with blanks. */
  loadFailed = signal(false);
  error = signal<string | null>(null);

  title = '';
  productType = '';
  researchCategory = 'Engineering';
  researchBackground = '';
  hasIPR = false;
  hasRightToUse = false;
  productDescription = '';
  technologyDescription = '';
  targetBeneficiaries = '';
  targetMarket = '';
  targetCustomerType = 'B2B';
  relevantMarketSize: number | null = null;
  potentialMarketSize: number | null = null;
  targetSubsectorIds: string[] = [];
  partnersNeeded: string[] = [];

  readonly researchCategories = ['Management', 'Engineering', 'NaturalScience'];
  readonly customerTypes = ['B2B', 'B2C', 'B2G'];
  readonly partnerTypes = PARTNER_TYPES;

  constructor(
    private route: ActivatedRoute,
    private router: Router,
    private innovationsService: InnovationsService
  ) {}

  async ngOnInit(): Promise<void> {
    this.innovationId = this.route.snapshot.paramMap.get('id');
    if (!this.innovationId) {
      return;
    }

    this.loading.set(true);
    const result = await this.innovationsService.getInnovationById(this.innovationId);
    if (result.success && result.data) {
      const innovation = result.data;
      this.title = innovation.ideaSummary.title;
      this.productType = innovation.ideaSummary.productType;
      this.researchCategory = innovation.ideaSummary.researchCategory;
      this.researchBackground = innovation.ideaSummary.researchBackground;
      this.productDescription = innovation.product.productDescription;
      this.technologyDescription = innovation.product.technologyDescription;
      this.targetBeneficiaries = innovation.product.targetBeneficiaries;
      this.targetMarket = innovation.market.targetMarket;
      this.targetCustomerType = innovation.market.targetCustomerType;
      this.relevantMarketSize = innovation.market.relevantMarketSize;
      this.potentialMarketSize = innovation.market.potentialMarketSize;
      this.targetSubsectorIds = innovation.targetSubsectors.map(s => s.subsectorId);
      this.partnersNeeded = innovation.collaborationRequirement.partnersNeeded?.split(',') ?? [];
    } else {
      this.error.set(result.error ?? 'Failed to load innovation.');
      this.loadFailed.set(true);
    }
    this.loading.set(false);
  }

  onSubsectorSelectionChange(ids: string[]): void {
    this.targetSubsectorIds = ids;
  }

  async save(): Promise<void> {
    this.saving.set(true);
    this.error.set(null);

    if (this.innovationId) {
      const result = await this.innovationsService.updateInnovation(this.innovationId, {
        title: this.title,
        productType: this.productType,
        researchCategory: this.researchCategory,
        researchBackground: this.researchBackground,
        productDescription: this.productDescription,
        technologyDescription: this.technologyDescription,
        targetBeneficiaries: this.targetBeneficiaries,
        targetMarket: this.targetMarket,
        targetCustomerType: this.targetCustomerType,
        relevantMarketSize: this.relevantMarketSize,
        potentialMarketSize: this.potentialMarketSize,
        targetSubsectorIds: this.targetSubsectorIds,
        partnersNeeded: this.partnersNeeded
      });

      this.saving.set(false);
      if (result.success) {
        this.router.navigate(['/innovations', this.innovationId]);
      } else {
        this.error.set(result.error ?? 'Failed to save changes.');
      }
      return;
    }

    const result = await this.innovationsService.createInnovation({
      title: this.title,
      productType: this.productType,
      researchCategory: this.researchCategory,
      researchBackground: this.researchBackground,
      hasIPR: this.hasIPR,
      hasRightToUse: this.hasRightToUse,
      productDescription: this.productDescription,
      technologyDescription: this.technologyDescription,
      targetBeneficiaries: this.targetBeneficiaries,
      targetMarket: this.targetMarket,
      targetCustomerType: this.targetCustomerType,
      relevantMarketSize: this.relevantMarketSize ?? undefined,
      potentialMarketSize: this.potentialMarketSize ?? undefined,
      targetSubsectorIds: this.targetSubsectorIds,
      partnersNeeded: this.partnersNeeded
    });

    this.saving.set(false);
    if (result.success && result.data) {
      this.router.navigate(['/innovations', result.data.innovationId]);
    } else {
      this.error.set(result.error ?? 'Failed to create innovation.');
    }
  }

  cancel(): void {
    this.router.navigate(['/innovations']);
  }
}
