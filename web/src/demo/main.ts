import { HashLocationStrategy, LocationStrategy } from '@angular/common';
import { HttpBackend } from '@angular/common/http';
import { mergeApplicationConfig } from '@angular/core';
import { bootstrapApplication } from '@angular/platform-browser';
import { App } from '../app/app';
import { appConfig } from '../app/app.config';
import { MemoryBackend } from './memory-backend';

/**
 * Starts the same app with two parts replaced: the requests are answered from memory, and the
 * page address goes behind a "#". A host of static files knows only the folder of the demo, so
 * without the "#" a reload would ask it for a file that doesn't exist.
 */
const demoConfig = mergeApplicationConfig(appConfig, {
  providers: [
    { provide: HttpBackend, useClass: MemoryBackend },
    { provide: LocationStrategy, useClass: HashLocationStrategy },
  ],
});

bootstrapApplication(App, demoConfig).catch((err) => console.error(err));
