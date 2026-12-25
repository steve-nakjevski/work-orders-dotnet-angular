import { HttpClient, provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { nextRequestTo } from './http';

describe('nextRequestTo', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
  });

  it('waits for a request that starts half a second later', async () => {
    const http = TestBed.inject(HttpClient);
    const late = setTimeout(() => http.get('/api/late').subscribe(), 500);

    try {
      (await nextRequestTo('/api/late')).flush(null);
    } finally {
      clearTimeout(late);
    }
  });
});
