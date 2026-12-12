import type { PluginMountContext } from '@lazytuihub/plugin-contract';
import { AlertDialog, DialogContainer } from '@react-spectrum/s2';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import type { CalendarApi } from '../../api';
import { formatCalendarError, resolveCalendarDisplayName, useCalendarI18n } from '../../i18n';
import { useCalendarStore } from '../../store';
import type { CalendarInfo } from '../../types';
import { ConnectCalDavDialog, DisconnectCalDavDialog } from './CalDavDialogs';
import { CalendarDialog } from './CalendarDialog';
import { EventEditorDialog } from './EventEditorDialog';
import { ImportIcsDialog } from './ImportIcsDialog';
import { SubscriptionDialog } from './SubscriptionDialog';

interface CalendarDialogsProps {
  readonly api: CalendarApi;
  readonly context: PluginMountContext;
  readonly calendars: readonly CalendarInfo[];
}

export function CalendarDialogs({ api, context, calendars }: CalendarDialogsProps) {
  const { locale, t } = useCalendarI18n();
  const queryClient = useQueryClient();
  const activeDialog = useCalendarStore((s) => s.activeDialog);
  const dialogNonce = useCalendarStore((s) => s.dialogNonce);
  const closeDialog = useCalendarStore((s) => s.closeDialog);
  const selectOccurrence = useCalendarStore((s) => s.selectOccurrence);

  const deleteCalendarMutation = useMutation({
    mutationFn: (calendar: CalendarInfo) => api.deleteCalendar(calendar.name, true),
    onSuccess: async () => {
      selectOccurrence(null, false);
      closeDialog();
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ['calendar-calendars'] }),
        queryClient.invalidateQueries({ queryKey: ['calendar-occurrences'] }),
        queryClient.invalidateQueries({ queryKey: ['calendar-chronicle'] }),
      ]);
      context.notify({
        tone: 'positive',
        title: t('calendar.toast.calendarDeleted'),
      });
    },
    onError: (error) => {
      closeDialog();
      context.notify({
        tone: 'negative',
        title: formatCalendarError(error, t),
      });
    },
  });

  const renderDialog = () => {
    if (!activeDialog) {
      return null;
    }

    switch (activeDialog.type) {
      case 'create-calendar':
        return (
          <CalendarDialog
            key={`create-cal-${dialogNonce}`}
            api={api}
            context={context}
            onClose={closeDialog}
          />
        );

      case 'edit-calendar':
        return (
          <CalendarDialog
            key={`edit-cal-${dialogNonce}-${activeDialog.calendar.name}`}
            api={api}
            context={context}
            calendar={activeDialog.calendar}
            onClose={closeDialog}
          />
        );

      case 'delete-calendar': {
        const cal = activeDialog.calendar;
        const name = resolveCalendarDisplayName(cal, locale);
        const isSub = cal.sourceKind === 'SUBSCRIPTION';
        return (
          <AlertDialog
            key={`delete-cal-${dialogNonce}-${cal.name}`}
            variant="destructive"
            title={
              isSub
                ? t('calendar.dialog.deleteCal.unsubscribeTitle', { name })
                : t('calendar.dialog.deleteCal.title', { name })
            }
            cancelLabel={t('calendar.common.cancel')}
            primaryActionLabel={
              isSub
                ? t('calendar.dialog.deleteCal.confirmUnsubscribe')
                : t('calendar.dialog.deleteCal.confirmDelete')
            }
            autoFocusButton="cancel"
            isPrimaryActionDisabled={deleteCalendarMutation.isPending}
            onCancel={closeDialog}
            onPrimaryAction={() => deleteCalendarMutation.mutate(cal)}
          >
            {cal.eventCount > 0
              ? t('calendar.dialog.deleteCal.bodyWithEvents', { count: cal.eventCount })
              : t('calendar.dialog.deleteCal.bodyEmpty')}
          </AlertDialog>
        );
      }

      case 'subscribe-calendar':
        return (
          <SubscriptionDialog
            key={`subscribe-${dialogNonce}`}
            api={api}
            context={context}
            onClose={closeDialog}
          />
        );

      case 'connect-caldav':
        return (
          <ConnectCalDavDialog
            key={`connect-caldav-${dialogNonce}`}
            api={api}
            context={context}
            onClose={closeDialog}
          />
        );

      case 'disconnect-caldav':
        return (
          <DisconnectCalDavDialog
            key={`disconnect-caldav-${dialogNonce}-${activeDialog.connection.name}`}
            api={api}
            context={context}
            connection={activeDialog.connection}
            onClose={closeDialog}
          />
        );

      case 'import-ics':
        return (
          <ImportIcsDialog
            key={`import-ics-${dialogNonce}-${activeDialog.calendar.name}`}
            api={api}
            context={context}
            calendar={activeDialog.calendar}
            onClose={closeDialog}
          />
        );

      case 'create-event':
        return (
          <EventEditorDialog
            key={`create-event-${dialogNonce}`}
            api={api}
            context={context}
            mode="create"
            initialDateKey={activeDialog.initialDateKey}
            initialHour={activeDialog.initialHour}
            defaultCalendarName={activeDialog.defaultCalendarName}
            calendars={calendars}
            onClose={closeDialog}
          />
        );

      case 'edit-event':
        return (
          <EventEditorDialog
            key={`edit-event-${dialogNonce}-${activeDialog.eventName}`}
            api={api}
            context={context}
            mode="edit"
            eventName={activeDialog.eventName}
            calendars={calendars}
            onClose={closeDialog}
          />
        );
    }
  };

  return (
    <DialogContainer
      onDismiss={() => {
        if (!deleteCalendarMutation.isPending) {
          closeDialog();
        }
      }}
    >
      {renderDialog()}
    </DialogContainer>
  );
}
