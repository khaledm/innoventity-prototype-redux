import { Component, OnInit, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { Router } from '@angular/router';
import { MatCardModule } from '@angular/material/card';
import { MatButtonModule } from '@angular/material/button';
import { MatChipsModule } from '@angular/material/chips';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatIconModule } from '@angular/material/icon';
import { AuthService } from '../../../core/auth/auth.service';
import { MatchingInnovation } from '../../../core/models/innovation.model';
import { ActorAffiliationsService, isEligibleForIndustryAffiliation } from '../../../core/services/actor-affiliations.service';
import { InnovationsService } from '../../../core/services/innovations.service';

/**
 * Partner actor view of published innovations intersecting their declared
 * affiliations (FR-008).
 */
@Component({
  selector: 'app-matching-innovations',
  standalone: true,
  imports: [CommonModule, MatCardModule, MatButtonModule, MatChipsModule, MatProgressSpinnerModule, MatIconModule],
  templateUrl: './matching-innovations.component.html',
  styleUrl: './matching-innovations.component.scss'
})
export class MatchingInnovationsComponent implements OnInit {
  loading = signal(true);
  error = signal<string | null>(null);
  hasAffiliations = signal(true);
  matches = signal<MatchingInnovation[]>([]);

  constructor(
    private innovationsService: InnovationsService,
    private affiliationsService: ActorAffiliationsService,
    private authService: AuthService,
    private router: Router
  ) {}

  isEligible(): boolean {
    return isEligibleForIndustryAffiliation(this.authService.currentUser());
  }

  async ngOnInit(): Promise<void> {
    if (this.isEligible()) {
      await this.load();
    }
    this.loading.set(false);
  }

  private async load(): Promise<void> {
    const affiliations = await this.affiliationsService.getAffiliations();
    if (!affiliations.success) {
      this.error.set(affiliations.error ?? 'Failed to load industry affiliations.');
      return;
    }
    if (!affiliations.data?.length) {
      this.hasAffiliations.set(false);
      return;
    }

    const result = await this.innovationsService.listMatchingInnovations();
    if (result.success && result.data) {
      this.matches.set(result.data);
    } else {
      this.error.set(result.error ?? 'Failed to load matching innovations.');
    }
  }

  goToAffiliations(): void {
    this.router.navigate(['/profile/industry-affiliations']);
  }

  viewDetail(innovationId: string): void {
    this.router.navigate(['/innovations', innovationId]);
  }
}
