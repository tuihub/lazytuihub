import type { PluginMountContext } from '@lazytuihub/plugin-contract';
import {
  Button,
  ButtonGroup,
  Content,
  Dialog,
  Heading,
  InlineAlert,
  Picker,
  PickerItem,
  Text,
  TextField,
} from '@react-spectrum/s2';
import FolderOpenIcon from '@react-spectrum/s2/icons/FolderOpen';
import FolderSearchIcon from '@react-spectrum/s2/icons/FolderSearch';
import { style } from '@react-spectrum/s2/style' with { type: 'macro' };
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { type FormEvent, useState } from 'react';
import type { GamesApi } from '../../api';
import { formatScannerDescription, formatScannerName } from '../../format';
import { formatGamesError, useGamesI18n } from '../../i18n';
import type { GamesOverview, ScanSummary } from '../../types';

interface ScanDirectoryDialogProps {
  readonly api: GamesApi;
  readonly context: PluginMountContext;
  readonly overview: GamesOverview | undefined;
  readonly onClose: () => void;
}

const formStackStyle = style({
  display: 'flex',
  flexDirection: 'column',
  gap: 12,
});

const pathRowStyle = style({
  display: 'flex',
  alignItems: 'end',
  gap: 8,
});

export function ScanDirectoryDialog({ api, context, overview, onClose }: ScanDirectoryDialogProps) {
  const { t } = useGamesI18n();
  const queryClient = useQueryClient();
  const scanners = overview?.scanners ?? [];

  const initialScanner = scanners.find((s) => s.id === 'discover')?.id ?? scanners[0]?.id ?? '';

  const [scanner, setScanner] = useState(initialScanner);
  const [rootPath, setRootPath] = useState('');
  const [isBrowsing, setIsBrowsing] = useState(false);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);
  const [summary, setSummary] = useState<ScanSummary | null>(null);
  const selectedScannerInfo = scanners.find((item) => item.id === scanner) ?? null;

  const scanMutation = useMutation({
    mutationFn: ({ selectedScanner, root }: { selectedScanner: string; root: string }) =>
      api.scanDirectory(selectedScanner, root),
    onSuccess: async (result) => {
      setSummary(result);
      setErrorMessage(null);
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ['overview'] }),
        queryClient.invalidateQueries({ queryKey: ['shelf'] }),
        queryClient.invalidateQueries({ queryKey: ['game'] }),
      ]);
      context.notify({
        tone: result.unreadable.length > 0 ? 'notice' : 'positive',
        title: t('games.scan.toastCompleteTitle', { count: result.foundCount }),
        description:
          result.unreadable.length > 0
            ? t('games.scan.toastSkippedDesc', { count: result.unreadable.length })
            : undefined,
      });
    },
    onError: (error) => {
      setErrorMessage(formatGamesError(error, t, t('games.scan.errorFallback')));
    },
  });

  const handleBrowse = async () => {
    setIsBrowsing(true);
    setErrorMessage(null);
    try {
      const picked = await context.browseDirectory(rootPath.trim() || undefined);
      if (picked !== null) {
        setRootPath(picked);
        setSummary(null);
      }
    } catch (error) {
      setErrorMessage(formatGamesError(error, t, t('games.scan.browseErrorFallback')));
    } finally {
      setIsBrowsing(false);
    }
  };

  const handleSubmit = (event?: FormEvent) => {
    event?.preventDefault();
    const trimmedRoot = rootPath.trim();
    if (!scanner) {
      setErrorMessage(t('games.scan.selectScannerError'));
      return;
    }
    if (!trimmedRoot) {
      setErrorMessage(t('games.scan.enterPathError'));
      return;
    }
    setErrorMessage(null);
    setSummary(null);
    scanMutation.mutate({ selectedScanner: scanner, root: trimmedRoot });
  };

  return (
    <Dialog size="M">
      <Heading slot="title">{t('games.scan.title')}</Heading>
      <Content>
        <form onSubmit={handleSubmit} className={formStackStyle}>
          <Text>{t('games.scan.intro')}</Text>

          <Picker
            label={t('games.scan.scannerLabel')}
            selectedKey={scanner}
            isDisabled={scanners.length === 0 || scanMutation.isPending}
            description={
              selectedScannerInfo ? formatScannerDescription(selectedScannerInfo, t) : undefined
            }
            onSelectionChange={(key) => {
              if (key) {
                setScanner(String(key));
                setSummary(null);
              }
            }}
          >
            {scanners.map((item) => (
              <PickerItem key={item.id} id={item.id}>
                {formatScannerName(item, t)}
              </PickerItem>
            ))}
          </Picker>

          <div className={pathRowStyle}>
            <TextField
              label={t('games.scan.pathLabel')}
              placeholder={t('games.scan.pathPlaceholder')}
              isRequired
              value={rootPath}
              onChange={(next) => {
                setRootPath(next);
                setSummary(null);
                if (errorMessage) setErrorMessage(null);
              }}
              styles={style({ flexGrow: 1 })}
            />
            <Button
              variant="secondary"
              isDisabled={isBrowsing || scanMutation.isPending}
              onPress={handleBrowse}
            >
              <FolderOpenIcon />
              <Text>{isBrowsing ? t('games.scan.browsing') : t('games.scan.browseButton')}</Text>
            </Button>
          </div>

          {errorMessage ? (
            <InlineAlert variant="negative">
              <Heading>{t('games.scan.errorHeading')}</Heading>
              <Text>{errorMessage}</Text>
            </InlineAlert>
          ) : null}

          {summary ? (
            <InlineAlert variant={summary.unreadable.length > 0 ? 'notice' : 'positive'}>
              <Heading>{t('games.scan.foundHeading', { count: summary.foundCount })}</Heading>
              <Content>
                {summary.unreadable.length === 0 ? (
                  <Text>{t('games.scan.allClean')}</Text>
                ) : (
                  <div className="games-unreadable-list">
                    <Text>
                      {t('games.scan.skippedPaths', { count: summary.unreadable.length })}
                    </Text>
                    <ul className="games-mono-list">
                      {summary.unreadable.map((path) => (
                        <li key={path} className="games-mono">
                          {path}
                        </li>
                      ))}
                    </ul>
                  </div>
                )}
              </Content>
            </InlineAlert>
          ) : null}
        </form>
      </Content>
      <ButtonGroup>
        <Button variant="secondary" onPress={onClose}>
          {summary ? t('games.common.done') : t('games.common.cancel')}
        </Button>
        <Button
          variant="accent"
          isDisabled={!scanner || !rootPath.trim() || scanMutation.isPending}
          onPress={() => handleSubmit()}
        >
          <FolderSearchIcon />
          <Text>
            {scanMutation.isPending ? t('games.scan.scanning') : t('games.scan.startButton')}
          </Text>
        </Button>
      </ButtonGroup>
    </Dialog>
  );
}
