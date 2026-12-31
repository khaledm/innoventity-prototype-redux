import { Injectable } from '@angular/core';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { firstValueFrom } from 'rxjs';
import { Result } from '../models/result.model';
import { ActorType, User } from '../models/user.model';
import { environment } from '../../../environments/environment';

export interface AffiliationItem {
  subsectorId: string;
  name: string;
}

const ELIGIBLE_ACTOR_TYPES = [ActorType.Manufacturing, ActorType.SalesMarketing, ActorType.RD];

/** Mirrors the API's Actor.IsEligibleForIndustryAffiliation(); the API still enforces it. */
export function isEligibleForIndustryAffiliation(user: User | null): boolean {
  return user !== null && ELIGIBLE_ACTOR_TYPES.includes(user.actorType);
}

@Injectable({ providedIn: 'root' })
export class ActorAffiliationsService {
  constructor(private http: HttpClient) {}

  async getAffiliations(): Promise<Result<AffiliationItem[]>> {
    try {
      const data = await firstValueFrom(
        this.http.get<AffiliationItem[]>(`${environment.apiBaseUrl}/actors/me/industry-affiliations`)
      );
      return { success: true, data };
    } catch (error) {
      return { success: false, error: this.mapError(error, 'Failed to load industry affiliations.') };
    }
  }

  async updateAffiliations(subsectorIds: string[]): Promise<Result<AffiliationItem[]>> {
    try {
      const data = await firstValueFrom(
        this.http.put<AffiliationItem[]>(`${environment.apiBaseUrl}/actors/me/industry-affiliations`, { subsectorIds })
      );
      return { success: true, data };
    } catch (error) {
      return { success: false, error: this.mapError(error, 'Failed to update industry affiliations.') };
    }
  }

  private mapError(error: unknown, fallback: string): string {
    if (error instanceof HttpErrorResponse) {
      if (error.status === 403) {
        return 'Industry affiliations are only available to Manufacturing, Sales & Marketing, and R&D actors.';
      }
      if (error.status === 400) {
        return 'One or more selected Subsectors are invalid or disabled.';
      }
      if (error.status === 401) {
        return 'Please log in to manage your industry affiliations.';
      }
    }
    return fallback;
  }
}
