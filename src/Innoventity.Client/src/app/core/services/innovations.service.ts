import { Injectable, signal } from '@angular/core';
import { HttpClient, HttpErrorResponse, HttpParams } from '@angular/common/http';
import { firstValueFrom } from 'rxjs';
import {
  InnovationDetail,
  InnovationListResponse,
  MatchingInnovation,
  SubmitInnovationResponse,
  CreateInnovationRequest,
  CreateInnovationResponse,
  UpdateInnovationRequest,
  UpdateInnovationResponse
} from '../models/innovation.model';
import { Result } from '../models/result.model';
import { environment } from '../../../environments/environment';

@Injectable({ providedIn: 'root' })
export class InnovationsService {
  // Private signals for state management
  private currentInnovationSignal = signal<InnovationDetail | null>(null);
  private loadingSignal = signal(false);
  private errorSignal = signal<string | null>(null);

  // Public computed signals
  currentInnovation = this.currentInnovationSignal.asReadonly();
  loading = this.loadingSignal.asReadonly();
  error = this.errorSignal.asReadonly();

  constructor(private http: HttpClient) {}

  async createInnovation(request: CreateInnovationRequest): Promise<Result<CreateInnovationResponse>> {
    try {
      const response = await firstValueFrom(
        this.http.post<CreateInnovationResponse>(`${environment.apiBaseUrl}/innovations`, request)
      );
      return { success: true, data: response };
    } catch (error) {
      let errorMessage = 'Failed to create innovation.';
      if (error instanceof HttpErrorResponse) {
        if (error.status === 400) {
          errorMessage = this.extractValidationMessage(error) ?? 'One or more fields are invalid.';
        } else if (error.status === 401) {
          errorMessage = 'Please log in to create an innovation.';
        } else if (error.status === 403) {
          errorMessage = 'Only Idea Generator actors can create innovations.';
        }
      }
      return { success: false, error: errorMessage };
    }
  }

  async updateInnovation(id: string, request: UpdateInnovationRequest): Promise<Result<UpdateInnovationResponse>> {
    try {
      const response = await firstValueFrom(
        this.http.put<UpdateInnovationResponse>(`${environment.apiBaseUrl}/innovations/${id}`, request)
      );
      return { success: true, data: response };
    } catch (error) {
      let errorMessage = 'Failed to update innovation.';
      if (error instanceof HttpErrorResponse) {
        if (error.status === 400) {
          errorMessage = this.extractValidationMessage(error) ?? 'One or more fields are invalid.';
        } else if (error.status === 401) {
          errorMessage = 'Please log in to update this innovation.';
        } else if (error.status === 403) {
          errorMessage = 'Only the innovation owner can update this innovation.';
        } else if (error.status === 409) {
          errorMessage = 'Only draft innovations can be edited.';
        }
      }
      return { success: false, error: errorMessage };
    }
  }

  /** Publishes a draft. An incomplete draft fails with one validationErrors message per unmet rule. */
  async submitInnovation(id: string): Promise<Result<SubmitInnovationResponse>> {
    try {
      const response = await firstValueFrom(
        this.http.patch<SubmitInnovationResponse>(`${environment.apiBaseUrl}/innovations/${id}/submit`, null)
      );
      return { success: true, data: response };
    } catch (error) {
      let errorMessage = 'Failed to submit innovation.';
      if (error instanceof HttpErrorResponse) {
        if (error.status === 400) {
          const errors = (error.error?.errors ?? {}) as Record<string, string[]>;
          return {
            success: false,
            error: 'This draft is not ready to submit yet.',
            validationErrors: Object.values(errors).flat()
          };
        } else if (error.status === 401) {
          errorMessage = 'Please log in to submit this innovation.';
        } else if (error.status === 403) {
          errorMessage = 'Only the innovation owner can submit this innovation.';
        } else if (error.status === 409) {
          errorMessage = 'This innovation is already published.';
        }
      }
      return { success: false, error: errorMessage };
    }
  }

  /** Published innovations intersecting the current partner actor's affiliations (FR-008). */
  async listMatchingInnovations(): Promise<Result<MatchingInnovation[]>> {
    try {
      const matches = await firstValueFrom(
        this.http.get<MatchingInnovation[]>(`${environment.apiBaseUrl}/innovations/matching`)
      );
      return { success: true, data: matches };
    } catch (error) {
      let errorMessage = 'Failed to load matching innovations.';
      if (error instanceof HttpErrorResponse && error.status === 401) {
        errorMessage = 'Please log in to view matching innovations.';
      }
      return { success: false, error: errorMessage };
    }
  }

  private extractValidationMessage(error: HttpErrorResponse): string | null {
    const errors = error.error?.errors as Record<string, string[]> | undefined;
    if (!errors) return null;
    const firstKey = Object.keys(errors)[0];
    return firstKey ? errors[firstKey][0] : null;
  }

  async listInnovations(params?: {
    taxonomyNodeId?: string;
    researchCategory?: string;
    page?: number;
    pageSize?: number;
  }): Promise<Result<InnovationListResponse>> {
    let httpParams = new HttpParams();
    if (params?.taxonomyNodeId) httpParams = httpParams.set('taxonomyNodeId', params.taxonomyNodeId);
    if (params?.researchCategory) httpParams = httpParams.set('researchCategory', params.researchCategory);
    if (params?.page) httpParams = httpParams.set('page', params.page.toString());
    if (params?.pageSize) httpParams = httpParams.set('pageSize', params.pageSize.toString());

    try {
      const response = await firstValueFrom(
        this.http.get<InnovationListResponse>(`${environment.apiBaseUrl}/innovations`, { params: httpParams })
      );
      return { success: true, data: response };
    } catch (error) {
      let errorMessage = 'Failed to load innovations.';
      if (error instanceof HttpErrorResponse && error.status === 401) {
        errorMessage = 'Please log in to view innovations.';
      }
      return { success: false, error: errorMessage };
    }
  }

  async getInnovationById(id: string): Promise<Result<InnovationDetail>> {
    this.loadingSignal.set(true);
    this.errorSignal.set(null);

    try {
      const innovation = await firstValueFrom(
        this.http.get<InnovationDetail>(`${environment.apiBaseUrl}/innovations/${id}`)
      );

      this.currentInnovationSignal.set(innovation);
      this.loadingSignal.set(false);

      return { success: true, data: innovation };
    } catch (error) {
      this.loadingSignal.set(false);

      let errorMessage = 'Failed to load innovation.';

      if (error instanceof HttpErrorResponse) {
        if (error.status === 404) {
          errorMessage = 'Innovation not found.';
        } else if (error.status === 401) {
          errorMessage = 'Please log in to view this innovation.';
        } else if (error.status === 403) {
          errorMessage = 'You do not have permission to view this innovation.';
        }
      }

      this.errorSignal.set(errorMessage);
      return { success: false, error: errorMessage };
    }
  }

  clearError(): void {
    this.errorSignal.set(null);
  }
}
