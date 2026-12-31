import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { MainNavComponent } from './main-nav.component';
import { AuthService } from '../../auth/auth.service';
import { ActorType, User } from '../../models/user.model';

describe('MainNavComponent', () => {
  let fixture: ComponentFixture<MainNavComponent>;
  const isAuthenticated = signal(false);
  const currentUser = signal<User | null>(null);

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [MainNavComponent],
      providers: [provideRouter([]), { provide: AuthService, useValue: { isAuthenticated, currentUser } }]
    }).compileComponents();
    fixture = TestBed.createComponent(MainNavComponent);
  });

  function renderedPaths(authenticated: boolean, actorType?: ActorType): (string | null)[] {
    isAuthenticated.set(authenticated);
    currentUser.set(actorType ? { actorId: '1', fullName: 'Test', actorType } : null);
    fixture.detectChanges();
    const anchors: HTMLAnchorElement[] = Array.from(fixture.nativeElement.querySelectorAll('nav a'));
    return anchors.map(a => a.getAttribute('href'));
  }

  const partnerPaths = ['/innovations', '/innovations-matching', '/profile/industry-affiliations'];

  it.each([
    [ActorType.IdeaGenerator, ['/innovations', '/innovations/new']],
    [ActorType.Manufacturing, partnerPaths],
    [ActorType.SalesMarketing, partnerPaths],
    [ActorType.RD, partnerPaths],
    [ActorType.Investor, ['/innovations']]
  ])('should offer %s only the pages that type can use', (actorType, paths) => {
    expect(renderedPaths(true, actorType)).toEqual(paths);
  });

  it('should render nothing before sign-in', () => {
    renderedPaths(false);
    expect(fixture.nativeElement.querySelector('nav')).toBeNull();
  });

  it('should cope with a token whose user was never stored', () => {
    expect(renderedPaths(true)).toEqual(['/innovations']);
  });

  it('should follow sign-in and sign-out without a reload', () => {
    expect(renderedPaths(true, ActorType.RD)).toEqual(partnerPaths);
    expect(renderedPaths(false)).toEqual([]);
  });
});
