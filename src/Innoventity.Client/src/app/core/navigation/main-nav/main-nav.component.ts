import { Component, computed } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';
import { AuthService } from '../../auth/auth.service';
import { ActorType } from '../../models/user.model';
import { isEligibleForIndustryAffiliation } from '../../services/actor-affiliations.service';

interface NavLink {
  path: string;
  label: string;
}

/**
 * Site-wide navigation. Offers only the pages the signed-in actor's type can use
 * (007-industry-taxonomy US1, US3, US4, FR-007); the API enforces the same rules.
 */
@Component({
  selector: 'app-main-nav',
  standalone: true,
  imports: [RouterLink, RouterLinkActive],
  templateUrl: './main-nav.component.html',
  styleUrl: './main-nav.component.scss'
})
export class MainNavComponent {
  links = computed<NavLink[]>(() => {
    if (!this.authService.isAuthenticated()) {
      return [];
    }

    const user = this.authService.currentUser();
    const links: NavLink[] = [{ path: '/innovations', label: 'Innovations' }];
    if (user?.actorType === ActorType.IdeaGenerator) {
      links.push({ path: '/innovations/new', label: 'New Innovation' });
    }
    if (isEligibleForIndustryAffiliation(user)) {
      links.push(
        { path: '/innovations-matching', label: 'Matching Innovations' },
        { path: '/profile/industry-affiliations', label: 'Industry Affiliations' }
      );
    }
    return links;
  });

  constructor(private authService: AuthService) {}
}
