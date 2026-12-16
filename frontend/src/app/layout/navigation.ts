import {
  faChartPie,
  faHouse,
  faReceipt,
  faRobot,
  faUsers,
  faWallet,
  IconDefinition,
} from '@fortawesome/free-solid-svg-icons';

export interface NavigationItem {
  label: string;
  path: string;
  icon: IconDefinition;
}

export const NAVIGATION_ITEMS: readonly NavigationItem[] = [
  { label: 'Início', path: '/', icon: faHouse },
  { label: 'Resumo', path: '/summary', icon: faChartPie },
  { label: 'Orçamento', path: '/budget', icon: faWallet },
  { label: 'Despesas', path: '/expenses', icon: faReceipt },
  { label: 'Grupo', path: '/group', icon: faUsers },
  { label: 'IA', path: '/ai', icon: faRobot },
];
