export interface OwnerDetail {
  id: string;
  firstName: string;
  lastName: string;
  displayName: string;
  /** Null unless the signed-in actor is the owner. */
  email: string | null;
  actorType: string;
}

export interface OwnerListItem {
  actorId: string;
  firstName: string;
  lastName: string;
  displayName: string;
}

export interface SubsectorRef {
  subsectorId: string;
  name: string;
}

export interface IdeaSummarySection {
  title: string;
  productType: string;
  researchBackground: string;
  researchCategory: string;
  iprStatus: string;
}

export interface ProductSection {
  productDescription: string;
  technologyDescription: string;
  productAdvantages: string;
  developmentPhase: string;
  developmentProcess: string;
  targetBeneficiaries: string;
  productKeywords: string;
  advantageKeywords: string;
}

export interface MarketSection {
  targetMarket: string;
  targetCustomerBase: string;
  targetCustomerType: string;
  relevantMarketSize: number | null;
  potentialMarketSize: number | null;
}

export interface CollaborationRequirementSection {
  partnersNeeded: string | null;
}

export interface IdeaSummaryListItem {
  title: string;
  productType: string;
  researchCategory: string;
}

export interface InnovationDetail {
  id: string;
  ideaToken: string;
  ownerId: string;
  owner: OwnerDetail | null;
  ideaSummary: IdeaSummarySection;
  product: ProductSection;
  market: MarketSection;
  collaborationRequirement: CollaborationRequirementSection;
  status: string;
  createdAt: string;
  submittedAt: string | null;
  targetSubsectors: SubsectorRef[];
}

export interface CreateInnovationRequest {
  title: string;
  productType: string;
  researchCategory: string;
  researchBackground: string;
  hasIPR: boolean;
  hasRightToUse: boolean;
  productDescription?: string;
  technologyDescription?: string;
  productAdvantages?: string;
  developmentPhase?: string;
  developmentProcess?: string;
  targetBeneficiaries?: string;
  relevantMarketSize?: number;
  potentialMarketSize?: number;
  targetMarket?: string;
  targetCustomerBase?: string;
  targetCustomerType?: string;
  productKeywords?: string;
  advantageKeywords?: string;
  targetSubsectorIds?: string[];
  partnersNeeded?: string[];
}

export interface CreateInnovationResponse {
  innovationId: string;
  ideaToken: string;
  status: string;
  createdAt: string;
  ownerId: string;
}

export interface UpdateInnovationRequest {
  title?: string;
  productType?: string;
  researchCategory?: string;
  researchBackground?: string;
  hasIPR?: boolean;
  productDescription?: string;
  technologyDescription?: string;
  productAdvantages?: string;
  developmentPhase?: string;
  developmentProcess?: string;
  targetMarket?: string;
  targetCustomerBase?: string;
  targetBeneficiaries?: string;
  targetCustomerType?: string;
  /** Left out = no change; null = clear the stored market size. */
  relevantMarketSize?: number | null;
  potentialMarketSize?: number | null;
  productKeywords?: string;
  advantageKeywords?: string;
  targetSubsectorIds?: string[];
  partnersNeeded?: string[];
}

export interface UpdateInnovationResponse {
  innovationId: string;
  ideaSummary: IdeaSummaryListItem;
  status: string;
  modifiedAt: string;
  ownerId: string;
}

export interface SubmitInnovationResponse {
  innovationId: string;
  status: string;
  submittedAt: string;
}

export interface InnovationListItem {
  innovationId: string;
  ideaSummary: IdeaSummaryListItem;
  status: string;
  submittedAt: string | null;
  owner: OwnerListItem;
  targetSubsectors: string[];
  partnersNeeded: string[];
}

export interface InnovationListResponse {
  items: InnovationListItem[];
  totalCount: number;
  page: number;
  pageSize: number;
}

/** Partner types an innovation can ask for, under the API's ActorType names. */
export const PARTNER_TYPES = [
  { value: 'RD', label: 'R&D' },
  { value: 'Manufacturing', label: 'Manufacturing' },
  { value: 'SalesMarketing', label: 'Sales & Marketing' },
  { value: 'Investor', label: 'Investor' }
];

/** @deprecated Use researchCategory string from API directly */
export enum ResearchCategory {
  Management = 'Management',
  Engineering = 'Engineering',
  NaturalScience = 'NaturalScience'
}

/** Published innovation whose target Subsectors intersect the current partner's affiliations. */
export interface MatchingInnovation {
  innovationId: string;
  title: string;
  productType: string;
  submittedAt: string | null;
  ownerDisplayName: string;
  targetSubsectors: string[];
}
