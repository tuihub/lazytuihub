import type { PluginMountContext } from '@lazytuihub/plugin-contract';
import {
  ActionButton,
  Button,
  ButtonGroup,
  Checkbox,
  Content,
  Dialog,
  Heading,
  InlineAlert,
  Text,
  TextArea,
} from '@react-spectrum/s2';
import UploadIcon from '@react-spectrum/s2/icons/Upload';
import { style } from '@react-spectrum/s2/style' with { type: 'macro' };
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { type ChangeEvent, useRef, useState } from 'react';
import type { CalendarApi } from '../../api';
import { formatCalendarError, resolveCalendarDisplayName, useCalendarI18n } from '../../i18n';
import type { CalendarInfo } from '../../types';

interface ImportIcsDialogProps {
  readonly api: CalendarApi;
  readonly context: PluginMountContext;
  readonly calendar: CalendarInfo;
  readonly onClose: () => void;
}

const fullWidthStyle = style({ width: 'full' });

const formStackStyle = style({
  display: 'flex',
  flexDirection: 'column',
  gap: 12,
});

export function ImportIcsDialog({ api, context, calendar, onClose }: ImportIcsDialogProps) {
  const { locale, t } = useCalendarI18n();
  const queryClient = useQueryClient();
  const fileInputRef = useRef<HTMLInputElement | null>(null);

  const [icsContent, setIcsContent] = useState('');
  const [selectedFilename, setSelectedFilename] = useState<string | null>(null);
  const [replaceExisting, setReplaceExisting] = useState(false);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);

  const calendarLabel = resolveCalendarDisplayName(calendar, locale);

  const importMutation = useMutation({
    mutationFn: () => api.importIcs(calendar.name, icsContent, replaceExisting),
    onSuccess: async (result) => {
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ['calendar-calendars'] }),
        queryClient.invalidateQueries({ queryKey: ['calendar-occurrences'] }),
        queryClient.invalidateQueries({ queryKey: ['calendar-chronicle'] }),
      ]);
      context.notify({
        tone: 'positive',
        title: t('calendar.toast.calendarImported', { name: calendarLabel }),
        description: t('calendar.toast.calendarImportedDesc', {
          imported: result.importedEventCount,
          updated: result.updatedEventCount,
          removed: result.removedEventCount,
        }),
      });
      onClose();
    },
    onError: (error) => {
      setErrorMessage(formatCalendarError(error, t));
    },
  });

  const handleFileChange = async (event: ChangeEvent<HTMLInputElement>) => {
    const file = event.target.files?.[0];
    if (!file) {
      return;
    }
    try {
      const text = await file.text();
      setIcsContent(text);
      setSelectedFilename(file.name);
      setErrorMessage(null);
    } catch (error) {
      setErrorMessage(formatCalendarError(error, t));
    }
  };

  const submit = () => {
    if (!icsContent.trim()) {
      setErrorMessage(t('calendar.dialog.import.emptyContent'));
      return;
    }
    setErrorMessage(null);
    importMutation.mutate();
  };

  return (
    <Dialog size="M" isKeyboardDismissDisabled={importMutation.isPending}>
      <Heading slot="title">{t('calendar.dialog.import.title', { name: calendarLabel })}</Heading>
      <Content>
        <div className={formStackStyle}>
          <div className="lth-cal-import-file-row">
            <input
              ref={fileInputRef}
              type="file"
              accept=".ics,text/calendar"
              className="lth-cal-sr-only"
              onChange={(e) => void handleFileChange(e)}
            />
            <ActionButton
              isDisabled={importMutation.isPending}
              onPress={() => fileInputRef.current?.click()}
            >
              <UploadIcon />
              <Text>{t('calendar.dialog.import.chooseFile')}</Text>
            </ActionButton>
            {selectedFilename ? (
              <span className="lth-cal-dialog-hint">
                {t('calendar.dialog.import.fileSelected', { filename: selectedFilename })}
              </span>
            ) : null}
          </div>

          <TextArea
            label={t('calendar.dialog.import.pasteLabel')}
            placeholder={t('calendar.dialog.import.pastePlaceholder')}
            isDisabled={importMutation.isPending}
            styles={fullWidthStyle}
            value={icsContent}
            onChange={(val) => {
              setIcsContent(val);
              if (errorMessage) setErrorMessage(null);
            }}
          />

          <Checkbox
            isSelected={replaceExisting}
            isDisabled={importMutation.isPending}
            onChange={setReplaceExisting}
          >
            {t('calendar.dialog.import.replaceLabel')}
          </Checkbox>

          {errorMessage ? (
            <InlineAlert variant="negative" fillStyle="subtleFill">
              <Heading>{t('calendar.dialog.import.errorHeading')}</Heading>
              <Content>{errorMessage}</Content>
            </InlineAlert>
          ) : null}
        </div>
      </Content>
      <ButtonGroup>
        <Button variant="secondary" isDisabled={importMutation.isPending} onPress={onClose}>
          {t('calendar.common.cancel')}
        </Button>
        <Button
          variant="accent"
          isPending={importMutation.isPending}
          isDisabled={icsContent.trim().length === 0}
          onPress={submit}
        >
          <Text>{t('calendar.dialog.import.submit')}</Text>
        </Button>
      </ButtonGroup>
    </Dialog>
  );
}
