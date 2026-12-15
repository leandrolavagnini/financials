import { Component, inject } from '@angular/core';
import { MatTab, MatTabContent, MatTabGroup } from '@angular/material/tabs';
import { ActivatedRoute } from '@angular/router';
import { Categories } from './categories';
import { InvestmentRatesTab } from './investment-rates';
import { RecurringItems } from './recurring-items';

@Component({
  selector: 'app-budget',
  imports: [Categories, InvestmentRatesTab, MatTab, MatTabContent, MatTabGroup, RecurringItems],
  template: `
    <h1>Orçamento</h1>

    <mat-tab-group mat-stretch-tabs="false" animationDuration="0ms" [selectedIndex]="initialTab">
      <mat-tab label="Receitas">
        <ng-template matTabContent>
          <app-recurring-items kind="incomes" />
        </ng-template>
      </mat-tab>
      <mat-tab label="Custos fixos">
        <ng-template matTabContent>
          <app-recurring-items kind="fixed-expenses" />
        </ng-template>
      </mat-tab>
      <mat-tab label="Investimentos">
        <ng-template matTabContent>
          <app-investment-rates />
        </ng-template>
      </mat-tab>
      <mat-tab label="Categorias">
        <ng-template matTabContent>
          <app-categories />
        </ng-template>
      </mat-tab>
    </mat-tab-group>
  `,
  styles: `
    :host {
      display: block;
      max-width: 880px;
    }

    h1 {
      margin: 0 0 8px;
      font: var(--mat-sys-headline-medium);
    }
  `,
})
export class Budget {
  protected readonly initialTab =
    inject(ActivatedRoute).snapshot.queryParamMap.get('tab') === 'investments' ? 2 : 0;
}
