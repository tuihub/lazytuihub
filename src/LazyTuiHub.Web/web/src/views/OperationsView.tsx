import {
  ActionButton,
  Content,
  Divider,
  Heading,
  InlineAlert,
  ProgressCircle,
  SearchField,
  Text,
} from '@react-spectrum/s2';
import Keyboard from '@react-spectrum/s2/icons/Keyboard';
import Refresh from '@react-spectrum/s2/icons/Refresh';
import { style } from '@react-spectrum/s2/style' with { type: 'macro' };
import { useMemo, useState } from 'react';
import {
  ActionExecutionForm,
  filterGroups,
  type SelectedAction,
  useCapabilitiesQuery,
} from '../components/OperationsRunner';
import { formatErrorMessage } from '../services/apiClient';
import { formatShortcutLabel } from '../services/shortcuts';

const pageContainer = style({
  display: 'flex',
  flexDirection: 'column',
  gap: 20,
  padding: 24,
  maxWidth: '[1200px]',
  width: 'full',
  marginX: 'auto',
  boxSizing: 'border-box',
});

const headerRow = style({
  display: 'flex',
  alignItems: 'center',
  justifyContent: 'space-between',
  gap: 12,
  flexWrap: 'wrap',
});

const titleGroup = style({
  display: 'flex',
  alignItems: 'center',
  gap: 12,
});

const workbenchGrid = style({
  display: 'grid',
  gridTemplateColumns: 'minmax(260px, 340px) minmax(0, 1fr)',
  gap: 16,
  minHeight: '[460px]',
});

const panelCard = style({
  backgroundColor: 'base',
  borderWidth: 1,
  borderStyle: 'solid',
  borderColor: 'gray-200',
  borderRadius: 'xl',
  padding: 16,
  display: 'flex',
  flexDirection: 'column',
  gap: 12,
  minHeight: 0,
  boxSizing: 'border-box',
});

const listScroll = style({
  display: 'flex',
  flexDirection: 'column',
  gap: 12,
  overflowY: 'auto',
  maxHeight: '[380px]',
  paddingEnd: 4,
});

const centerState = style({
  display: 'flex',
  flexDirection: 'column',
  alignItems: 'center',
  justifyContent: 'center',
  gap: 12,
  padding: 32,
});

const mutedText = style({
  font: 'body-sm',
  color: 'neutral-subdued',
});

export function OperationsView() {
  const [search, setSearch] = useState('');
  const [selectedKey, setSelectedKey] = useState<string | null>(null);
  const query = useCapabilitiesQuery(true);
  const filtered = useMemo(() => filterGroups(query.data, search), [query.data, search]);

  const selected: SelectedAction | null = useMemo(() => {
    for (const group of filtered) {
      for (const action of group.actions) {
        const key = `${group.group}:${action.action}`;
        if (key === selectedKey) {
          return { group: group.group, action };
        }
      }
    }
    const firstGroup = filtered[0];
    if (firstGroup && firstGroup.actions.length > 0) {
      return { group: firstGroup.group, action: firstGroup.actions[0] };
    }
    return null;
  }, [filtered, selectedKey]);

  return (
    <div className="lth-scroll-page">
      <div className={pageContainer}>
        <header className={headerRow}>
          <div className={titleGroup}>
            <Keyboard />
            <div>
              <Heading level={1} styles={style({ margin: 0, font: 'heading-lg' })}>
                Operations
              </Heading>
              <Text styles={mutedText}>
                Discover and invoke typed plugin and host capabilities directly, or press{' '}
                <kbd className="lth-kbd">{formatShortcutLabel('Mod+K')}</kbd> from anywhere.
              </Text>
            </div>
          </div>

          <ActionButton onPress={() => void query.refetch()} isDisabled={query.isFetching}>
            <Refresh />
            <Text>Refresh</Text>
          </ActionButton>
        </header>

        {query.isLoading ? (
          <div className={centerState}>
            <ProgressCircle aria-label="Loading capabilities" isIndeterminate />
            <Text>Loading capabilities...</Text>
          </div>
        ) : query.isError ? (
          <InlineAlert variant="negative">
            <Heading>Unable to load capabilities</Heading>
            <Content>{formatErrorMessage(query.error, 'Capability catalog failed.')}</Content>
          </InlineAlert>
        ) : (
          <div className={workbenchGrid}>
            <section className={panelCard} aria-label="Operation catalog">
              <SearchField
                aria-label="Search capabilities"
                placeholder="Search operations..."
                value={search}
                onChange={setSearch}
                styles={style({ width: 'full' })}
              />
              <Divider />
              <div className={listScroll}>
                {filtered.length === 0 ? (
                  <Text styles={mutedText}>No matching capabilities.</Text>
                ) : (
                  filtered.map((group) => (
                    <div key={group.group} className="lth-cap-group">
                      <div className="lth-cap-group-title">{group.group}</div>
                      {group.actions.map((action) => {
                        const key = `${group.group}:${action.action}`;
                        const active =
                          selected?.group === group.group &&
                          selected.action.action === action.action;
                        return (
                          <button
                            key={key}
                            type="button"
                            className={`lth-cap-item${active ? ' is-active' : ''}`}
                            onClick={() => setSelectedKey(key)}
                          >
                            <div className="lth-cap-item-main">
                              <span className="lth-cap-item-name">{action.action}</span>
                              {action.description ? (
                                <span className="lth-cap-item-desc">{action.description}</span>
                              ) : null}
                            </div>
                          </button>
                        );
                      })}
                    </div>
                  ))
                )}
              </div>
            </section>

            <section className={panelCard} aria-label="Operation parameters and output">
              {selected ? (
                <ActionExecutionForm
                  key={`${selected.group}:${selected.action.action}`}
                  selected={selected}
                />
              ) : (
                <div className={centerState}>
                  <Text styles={mutedText}>
                    Select an operation from the list to inspect and run it.
                  </Text>
                </div>
              )}
            </section>
          </div>
        )}
      </div>
    </div>
  );
}
