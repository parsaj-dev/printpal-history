import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';

@Component({
  selector: 'app-not-found',
  imports: [RouterLink],
  template: `
    <h1>Nothing at this address</h1>
    <p class="lede"><a routerLink="/">Go to the overview</a></p>
  `,
})
export class NotFound {}
