import { Injectable, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { firstValueFrom } from 'rxjs';
import { environment } from '../../../environments/environment';

export interface IndustrySubsectorNode {
  id: string;
  name: string;
}

export interface IndustrySectorNode {
  id: string;
  name: string;
  subsectors: IndustrySubsectorNode[];
}

export interface IndustrySuperSectorNode {
  id: string;
  name: string;
  sectors: IndustrySectorNode[];
}

export interface IndustryNode {
  id: string;
  name: string;
  superSectors: IndustrySuperSectorNode[];
}

/** A node picked at any level of the tree, e.g. as a discovery filter. */
export interface TaxonomyNodeSelection {
  id: string;
  name: string;
}

export interface SubsectorLeaf {
  subsector: IndustrySubsectorNode;
  path: string;
}

@Injectable({ providedIn: 'root' })
export class IndustriesService {
  private treeSignal = signal<IndustryNode[]>([]);
  private loadedSignal = signal(false);

  tree = this.treeSignal.asReadonly();

  constructor(private http: HttpClient) {}

  /**
   * Fetches the full taxonomy tree once and caches it for the session — the picker's
   * live search (FR-011) runs client-side over this cached tree rather than issuing
   * a request per keystroke.
   */
  async loadTree(): Promise<IndustryNode[]> {
    if (this.loadedSignal()) {
      return this.treeSignal();
    }

    const tree = await firstValueFrom(
      this.http.get<IndustryNode[]>(`${environment.apiBaseUrl}/industries`)
    );
    this.treeSignal.set(tree);
    this.loadedSignal.set(true);
    return tree;
  }

  /** Flattens the tree into every leaf Subsector with its full ancestor path, for search. */
  flattenLeaves(tree: IndustryNode[]): SubsectorLeaf[] {
    const leaves: SubsectorLeaf[] = [];
    for (const industry of tree) {
      for (const superSector of industry.superSectors) {
        for (const sector of superSector.sectors) {
          for (const subsector of sector.subsectors) {
            leaves.push({
              subsector,
              path: `${industry.name} > ${superSector.name} > ${sector.name} > ${subsector.name}`
            });
          }
        }
      }
    }
    return leaves;
  }
}
