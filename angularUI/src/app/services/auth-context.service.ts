import { Injectable, computed, signal } from '@angular/core';
import { CountryRole, UserProfileDto } from '../models/api.models';

const STORAGE_KEY = 'cds.activeUserId';

@Injectable({ providedIn: 'root' })
export class AuthContextService {
  readonly users = signal<UserProfileDto[]>([]);
  readonly activeUserId = signal<string>(this.loadStoredUserId());

  readonly activeUser = computed<UserProfileDto | null>(() => {
    const id = this.activeUserId();
    return this.users().find((u) => u.id === id) ?? null;
  });

  readonly editorCountries = computed<string[]>(() => {
    const user = this.activeUser();
    if (!user) {
      return [];
    }
    return user.roles
      .filter((r) => r.role === CountryRole.CountryEditor)
      .map((r) => r.countryCode);
  });

  readonly accessibleCountries = computed<string[]>(() => {
    const user = this.activeUser();
    if (!user) {
      return [];
    }
    return Array.from(new Set(user.roles.map((r) => r.countryCode)));
  });

  setUsers(users: UserProfileDto[]): void {
    this.users.set(users);
    if (users.length === 0) {
      return;
    }

    const current = this.activeUserId();
    if (!current || !users.some((u) => u.id === current)) {
      const defaultUser = users.find((u) => u.id === 'editor-frd-1') ?? users[0];
      this.setActiveUserId(defaultUser.id);
    }
  }

  setActiveUserId(userId: string): void {
    this.activeUserId.set(userId);
    try {
      localStorage.setItem(STORAGE_KEY, userId);
    } catch {
      // Ignore storage errors in restricted contexts.
    }
  }

  hasRole(countryCode: string, role: CountryRole): boolean {
    const user = this.activeUser();
    if (!user) {
      return false;
    }
    return user.roles.some(
      (r) => r.countryCode.toUpperCase() === countryCode.toUpperCase() && r.role === role,
    );
  }

  private loadStoredUserId(): string {
    try {
      return localStorage.getItem(STORAGE_KEY) ?? 'editor-frd-1';
    } catch {
      return 'editor-frd-1';
    }
  }
}
