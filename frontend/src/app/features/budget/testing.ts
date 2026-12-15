import { HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';

export function page(element: () => HTMLElement, http: () => HttpTestingController) {
  async function settle(): Promise<void> {
    await new Promise((resolve) => setTimeout(resolve));
    TestBed.tick();
  }

  return {
    settle,
    text: (selector: string) => element().querySelector(selector)?.textContent?.trim() ?? '',
    texts: (selector: string) =>
      Array.from(element().querySelectorAll(selector), (item) =>
        item.textContent!.replace(/\s+/g, ' ').trim(),
      ),
    async flush(url: string, body: unknown, method = 'GET'): Promise<void> {
      http()
        .expectOne((request) => request.method === method && request.url === url)
        .flush(body as object);
      await settle();
    },
    async type(selector: string, value: string): Promise<void> {
      const field = element().querySelector<HTMLInputElement | HTMLSelectElement>(selector)!;
      field.value = value;
      field.dispatchEvent(new Event('input'));
      field.dispatchEvent(new Event('change'));
      await settle();
    },
    async submit(selector: string): Promise<void> {
      element()
        .querySelector(selector)!
        .dispatchEvent(new Event('submit', { cancelable: true }));
      await settle();
    },
    async click(selector: string): Promise<void> {
      element().querySelector<HTMLButtonElement>(selector)!.click();
      await settle();
    },
  };
}
