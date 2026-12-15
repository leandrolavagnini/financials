import {
  afterRenderEffect,
  Component,
  DestroyRef,
  ElementRef,
  inject,
  input,
  viewChild,
} from '@angular/core';
import { ArcElement, Chart, DoughnutController, Tooltip } from 'chart.js';
import { formatMoney } from '../budget/format';
import { Slice } from './colors';

Chart.register(ArcElement, DoughnutController, Tooltip);

@Component({
  selector: 'app-category-chart',
  template: `
    <canvas #canvas role="img" aria-label="Gráfico de gastos por categoria, detalhado na tabela">
    </canvas>
  `,
  styles: `
    :host {
      display: block;
      position: relative;
      height: 260px;
    }
  `,
})
export class CategoryChart {
  readonly slices = input.required<Slice[]>();
  readonly surface = input.required<string>();

  private readonly canvas = viewChild.required<ElementRef<HTMLCanvasElement>>('canvas');
  private chart?: Chart<'doughnut'>;

  constructor() {
    afterRenderEffect(() => this.draw(this.slices(), this.surface()));
    inject(DestroyRef).onDestroy(() => this.chart?.destroy());
  }

  private draw(slices: Slice[], surface: string): void {
    this.chart?.destroy();
    this.chart = new Chart(this.canvas().nativeElement, {
      type: 'doughnut',
      data: {
        labels: slices.map((slice) => slice.label),
        datasets: [
          {
            data: slices.map((slice) => slice.value),
            backgroundColor: slices.map((slice) => slice.color),
            borderColor: surface,
            borderWidth: 2,
          },
        ],
      },
      options: {
        animation: false,
        maintainAspectRatio: false,
        cutout: '65%',
        plugins: {
          tooltip: { callbacks: { label: (item) => ` ${formatMoney(item.parsed)}` } },
        },
      },
    });
  }
}
