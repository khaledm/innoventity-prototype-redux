export interface User {
  actorId: string;
  fullName: string;
  actorType: ActorType;
}

/** Values match the API's ActorType enum names (Domain/Entities/ActorType.cs), which is what it accepts and returns. */
export enum ActorType {
  IdeaGenerator = 'IdeaGenerator',
  Investor = 'Investor',
  RD = 'RD',
  Manufacturing = 'Manufacturing',
  SalesMarketing = 'SalesMarketing'
}

export interface LoginRequest {
  email: string;
  password: string;
  actorType: ActorType;
}

export interface LoginResponse {
  accessToken: string;
  refreshToken: string;
  actor: User;
}
