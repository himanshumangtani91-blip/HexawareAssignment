import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { App } from './app';
import { CountryRole } from './models/workflow.enums';

describe('App', () => {
  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [App],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    }).compileComponents();
  });

  it('should create the app and render the title', () => {
    const fixture = TestBed.createComponent(App);
    const httpMock = TestBed.inject(HttpTestingController);

    fixture.detectChanges();

    const usersReq = httpMock.expectOne('/api/directory/users');
    usersReq.flush([
      {
        id: 'editor-frd-1',
        displayName: 'Elena Vance',
        email: 'elena.vance@freedonia.example',
        roles: [{ countryCode: 'FRD', role: CountryRole.CountryEditor }],
      },
    ]);

    const compiled = fixture.nativeElement as HTMLElement;
    expect(compiled.querySelector('h1')?.textContent).toContain('Country Document Submission');
  });
});
