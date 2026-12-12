import type { PluginMountContext } from '@lazytuihub/plugin-contract';
import {
  ActionButton,
  Badge,
  Button,
  ButtonGroup,
  Content,
  Dialog,
  Divider,
  Heading,
  InlineAlert,
  ProgressCircle,
  Text,
  TextArea,
  TextField,
} from '@react-spectrum/s2';
import AddIcon from '@react-spectrum/s2/icons/Add';
import CloseIcon from '@react-spectrum/s2/icons/Close';
import UndoIcon from '@react-spectrum/s2/icons/Undo';
import { style } from '@react-spectrum/s2/style' with { type: 'macro' };
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { type FormEvent, useEffect, useState } from 'react';
import { type GamesApi, getErrorMessage } from '../../api';
import { getUpstreamField } from '../../format';
import type { GameDetail, GamesOverview } from '../../types';

interface EditMetadataDialogProps {
  readonly api: GamesApi;
  readonly context: PluginMountContext;
  readonly overview: GamesOverview | undefined;
  readonly gameId: string;
  readonly onClose: () => void;
}

interface FieldDraft {
  readonly value: string;
  readonly state: 'upstream' | 'override' | 'restore';
}

const formStackStyle = style({
  display: 'flex',
  flexDirection: 'column',
  gap: 16,
});

const categoryInputRowStyle = style({
  display: 'flex',
  alignItems: 'end',
  gap: 8,
});

const DEFAULT_EDITABLE_FIELDS = [
  'Released',
  'Developers',
  'Publishers',
  'Other title',
  'Cover',
  'Description',
];

function createInitialDrafts(
  detail: GameDetail,
  editableFields: readonly string[],
): Record<string, FieldDraft> {
  const result: Record<string, FieldDraft> = {};
  for (const fieldName of editableFields) {
    const hasOverride = Object.hasOwn(detail.overrides, fieldName);
    if (hasOverride) {
      result[fieldName] = { value: detail.overrides[fieldName] ?? '', state: 'override' };
    } else {
      const upstream = getUpstreamField(detail.sources, fieldName);
      result[fieldName] = { value: upstream?.value ?? '', state: 'upstream' };
    }
  }
  return result;
}

export function EditMetadataDialog({
  api,
  context,
  overview,
  gameId,
  onClose,
}: EditMetadataDialogProps) {
  const queryClient = useQueryClient();
  const editableFields =
    overview?.editableFields && overview.editableFields.length > 0
      ? overview.editableFields
      : DEFAULT_EDITABLE_FIELDS;

  const detailQuery = useQuery({
    queryKey: ['game', gameId],
    queryFn: ({ signal }) => api.getGame(gameId, signal),
  });

  const [initializedFor, setInitializedFor] = useState<string | null>(null);
  const [title, setTitle] = useState('');
  const [categories, setCategories] = useState<string[]>([]);
  const [categoryInput, setCategoryInput] = useState('');
  const [fieldDrafts, setFieldDrafts] = useState<Record<string, FieldDraft>>({});
  const [saveError, setSaveError] = useState<string | null>(null);

  useEffect(() => {
    const detail = detailQuery.data;
    if (!detail || initializedFor === detail.entry.id) return;
    setInitializedFor(detail.entry.id);
    setTitle(detail.entry.title);
    setCategories([...detail.entry.categories]);
    setFieldDrafts(createInitialDrafts(detail, editableFields));
  }, [detailQuery.data, editableFields, initializedFor]);

  const saveMutation = useMutation({
    mutationFn: async () => {
      const detail = detailQuery.data;
      if (!detail) throw new Error('Game details are not loaded.');
      const trimmedTitle = title.trim();
      if (!trimmedTitle) {
        throw new Error('A game title is required.');
      }

      const fieldsPayload: Record<string, string | null> = {};
      for (const fieldName of editableFields) {
        const draft = fieldDrafts[fieldName];
        if (!draft) continue;
        const hadSavedOverride = Object.hasOwn(detail.overrides, fieldName);
        const savedOverride = detail.overrides[fieldName];

        if (draft.state === 'restore') {
          if (hadSavedOverride) {
            fieldsPayload[fieldName] = null;
          }
        } else if (draft.state === 'override') {
          if (draft.value.trim().length === 0) {
            if (hadSavedOverride) {
              fieldsPayload[fieldName] = null;
            }
          } else if (!hadSavedOverride || draft.value !== savedOverride) {
            fieldsPayload[fieldName] = draft.value;
          }
        }
      }

      return api.patchFields(gameId, {
        title: trimmedTitle,
        categories,
        fields: fieldsPayload,
      });
    },
    onSuccess: async (updated) => {
      queryClient.setQueryData(['game', gameId], updated);
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ['shelf'] }),
        queryClient.invalidateQueries({ queryKey: ['overview'] }),
      ]);
      context.notify({
        tone: 'positive',
        title: `Saved "${updated.entry.title}"`,
        description: 'Metadata and personal overrides were updated.',
      });
      onClose();
    },
    onError: (error) => {
      // Preserve every unsaved draft value on failure so user can correct and retry.
      setSaveError(getErrorMessage(error, 'Failed to save metadata changes.'));
    },
  });

  const addCategory = (raw: string) => {
    const trimmed = raw.trim();
    if (!trimmed) return;
    setCategories((prev) => (prev.includes(trimmed) ? prev : [...prev, trimmed]));
    setCategoryInput('');
  };

  const removeCategory = (cat: string) => {
    setCategories((prev) => prev.filter((item) => item !== cat));
  };

  const updateFieldValue = (fieldName: string, nextValue: string, detail: GameDetail) => {
    const upstream = getUpstreamField(detail.sources, fieldName);
    const hadSavedOverride = Object.hasOwn(detail.overrides, fieldName);
    const upstreamValue = upstream?.value ?? '';

    let nextState: FieldDraft['state'] = 'override';
    if (!hadSavedOverride && nextValue === upstreamValue) {
      nextState = 'upstream';
    }

    setFieldDrafts((prev) => ({
      ...prev,
      [fieldName]: { value: nextValue, state: nextState },
    }));
    if (saveError) setSaveError(null);
  };

  const restoreFieldToSource = (fieldName: string, detail: GameDetail) => {
    const upstream = getUpstreamField(detail.sources, fieldName);
    const hadSavedOverride = Object.hasOwn(detail.overrides, fieldName);
    setFieldDrafts((prev) => ({
      ...prev,
      [fieldName]: {
        value: upstream?.value ?? '',
        state: hadSavedOverride ? 'restore' : 'upstream',
      },
    }));
    if (saveError) setSaveError(null);
  };

  const handleSubmit = (event?: FormEvent) => {
    event?.preventDefault();
    setSaveError(null);
    saveMutation.mutate();
  };

  const detail = detailQuery.data;
  const suggestedCategories = (overview?.categories ?? []).filter(
    (cat) => !categories.includes(cat),
  );

  return (
    <Dialog size="L">
      <Heading slot="title">Edit Metadata</Heading>
      <Content>
        {detailQuery.isPending || !detail || initializedFor !== detail.entry.id ? (
          <div className="games-dialog-loading">
            <ProgressCircle aria-label="Loading metadata" isIndeterminate size="S" />
            <Text>Loading metadata…</Text>
          </div>
        ) : (
          <form onSubmit={handleSubmit} className={formStackStyle}>
            {saveError ? (
              <InlineAlert variant="negative">
                <Heading>Could not save changes</Heading>
                <Text>{saveError} Your unsaved edits have been preserved below.</Text>
              </InlineAlert>
            ) : null}

            <TextField
              label="Primary title"
              isRequired
              value={title}
              onChange={(next) => {
                setTitle(next);
                if (saveError) setSaveError(null);
              }}
            />

            <div className="games-edit-categories">
              <div className={categoryInputRowStyle}>
                <TextField
                  label="Categories"
                  placeholder="Add a category (e.g., RPG, Indie)"
                  value={categoryInput}
                  onChange={setCategoryInput}
                  onKeyDown={(event) => {
                    if (event.key === 'Enter') {
                      event.preventDefault();
                      addCategory(categoryInput);
                    }
                  }}
                  styles={style({ flexGrow: 1 })}
                />
                <Button
                  variant="secondary"
                  isDisabled={!categoryInput.trim()}
                  onPress={() => addCategory(categoryInput)}
                >
                  <AddIcon />
                  <Text>Add</Text>
                </Button>
              </div>

              {categories.length > 0 ? (
                <div className="games-chip-row">
                  {categories.map((cat) => (
                    <span key={cat} className="games-removable-chip">
                      <span>{cat}</span>
                      <button
                        type="button"
                        className="games-removable-chip-btn"
                        aria-label={`Remove category ${cat}`}
                        onClick={() => removeCategory(cat)}
                      >
                        <CloseIcon />
                      </button>
                    </span>
                  ))}
                </div>
              ) : (
                <span className="games-field-hint">No categories assigned.</span>
              )}

              {suggestedCategories.length > 0 ? (
                <div className="games-suggested-cats">
                  <span className="games-field-hint">Existing:</span>
                  {suggestedCategories.slice(0, 8).map((cat) => (
                    <button
                      key={cat}
                      type="button"
                      className="games-category-chip"
                      onClick={() => addCategory(cat)}
                    >
                      + {cat}
                    </button>
                  ))}
                </div>
              ) : null}
            </div>

            <Divider size="S" />

            <div className="games-edit-fields-list">
              {editableFields.map((fieldName) => {
                const draft = fieldDrafts[fieldName] ?? { value: '', state: 'upstream' as const };
                const upstream = getUpstreamField(detail.sources, fieldName);
                const hadSavedOverride = Object.hasOwn(detail.overrides, fieldName);
                const canRestore = draft.state === 'override';
                const isMultiline = fieldName === 'Description';

                return (
                  <div key={fieldName} className="games-edit-field-row">
                    <div className="games-edit-field-header">
                      <span className="games-edit-field-label">{fieldName}</span>
                      <div className="games-provenance-badges">
                        {draft.state === 'override' ? (
                          <Badge variant="notice" fillStyle="subtle" size="S">
                            Personal override
                          </Badge>
                        ) : draft.state === 'restore' ? (
                          <Badge variant="informative" fillStyle="subtle" size="S">
                            Will restore source
                          </Badge>
                        ) : upstream ? (
                          <Badge variant="neutral" fillStyle="subtle" size="S">
                            {upstream.source}
                          </Badge>
                        ) : (
                          <Badge variant="neutral" fillStyle="outline" size="S">
                            No upstream value
                          </Badge>
                        )}
                        {canRestore ? (
                          <ActionButton
                            size="XS"
                            isQuiet
                            onPress={() => restoreFieldToSource(fieldName, detail)}
                          >
                            <UndoIcon />
                            <Text>Restore source value</Text>
                          </ActionButton>
                        ) : null}
                      </div>
                    </div>

                    {isMultiline ? (
                      <TextArea
                        aria-label={fieldName}
                        value={draft.value}
                        placeholder={
                          upstream ? upstream.value : `Enter ${fieldName.toLowerCase()}…`
                        }
                        onChange={(next) => updateFieldValue(fieldName, next, detail)}
                      />
                    ) : (
                      <TextField
                        aria-label={fieldName}
                        value={draft.value}
                        placeholder={
                          upstream ? upstream.value : `Enter ${fieldName.toLowerCase()}…`
                        }
                        onChange={(next) => updateFieldValue(fieldName, next, detail)}
                      />
                    )}

                    {upstream && (draft.state === 'override' || hadSavedOverride) ? (
                      <span className="games-field-hint">
                        Upstream ({upstream.source}): {upstream.value}
                      </span>
                    ) : null}
                  </div>
                );
              })}
            </div>
          </form>
        )}
      </Content>
      <ButtonGroup>
        <Button variant="secondary" onPress={onClose}>
          Cancel
        </Button>
        <Button
          variant="accent"
          isDisabled={!detail || saveMutation.isPending || !title.trim()}
          onPress={() => handleSubmit()}
        >
          {saveMutation.isPending ? 'Saving…' : 'Save Changes'}
        </Button>
      </ButtonGroup>
    </Dialog>
  );
}
