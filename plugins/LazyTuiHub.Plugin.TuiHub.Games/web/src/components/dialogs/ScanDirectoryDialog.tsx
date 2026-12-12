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
import { type GamesApi, getErrorMessage } from '../../api';
import { formatScannerDescription, formatScannerLabel } from '../../format';
import type { GamesOverview, ScanSummary } from '../../types';

interface ScanDirectoryDialogProps {
  readonly api: GamesApi;
  readonly context: PluginMountContext;
  readonly overview: GamesOverview | undefined;
  readonly defaultScanner?: string;
  readonly defaultRoot?: string;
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

export function ScanDirectoryDialog({
  api,
  context,
  overview,
  defaultScanner,
  defaultRoot,
  onClose,
}: ScanDirectoryDialogProps) {
  const queryClient = useQueryClient();
  const scanners = overview?.scanners ?? [];

  const initialScanner =
    (defaultScanner && scanners.some((s) => s.id === defaultScanner) ? defaultScanner : null) ??
    scanners.find((s) => s.id === 'discover')?.id ??
    scanners[0]?.id ??
    '';

  const [scanner, setScanner] = useState(initialScanner);
  const [rootPath, setRootPath] = useState(defaultRoot ?? '');
  const [isBrowsing, setIsBrowsing] = useState(false);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);
  const [summary, setSummary] = useState<ScanSummary | null>(null);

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
        title: `Scan complete (${result.found} found)`,
        description:
          result.unreadable.length > 0
            ? `${result.unreadable.length} unreadable path(s) skipped.`
            : undefined,
      });
    },
    onError: (error) => {
      setErrorMessage(getErrorMessage(error, 'Directory scan failed.'));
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
      setErrorMessage(getErrorMessage(error, 'Could not open folder browser.'));
    } finally {
      setIsBrowsing(false);
    }
  };

  const handleSubmit = (event?: FormEvent) => {
    event?.preventDefault();
    const trimmedRoot = rootPath.trim();
    if (!scanner) {
      setErrorMessage('Select a scanner first.');
      return;
    }
    if (!trimmedRoot) {
      setErrorMessage('Enter or browse for a local folder path.');
      return;
    }
    setErrorMessage(null);
    setSummary(null);
    scanMutation.mutate({ selectedScanner: scanner, root: trimmedRoot });
  };

  return (
    <Dialog size="M">
      <Heading slot="title">Scan Local Directory</Heading>
      <Content>
        <form onSubmit={handleSubmit} className={formStackStyle}>
          <Text>
            Detect locally installed games on the host machine and attach their installation paths
            and engine/store clues to your library.
          </Text>

          <Picker
            label="Scanner"
            selectedKey={scanner}
            isDisabled={scanners.length === 0 || scanMutation.isPending}
            description={scanner ? formatScannerDescription(scanner) : undefined}
            onSelectionChange={(key) => {
              if (key) {
                setScanner(String(key));
                setSummary(null);
              }
            }}
          >
            {scanners.map((item) => (
              <PickerItem key={item.id} id={item.id}>
                {formatScannerLabel(item.id)}
              </PickerItem>
            ))}
          </Picker>

          <div className={pathRowStyle}>
            <TextField
              label="Folder path"
              placeholder="/path/to/games"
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
              <Text>{isBrowsing ? 'Browsing…' : 'Browse…'}</Text>
            </Button>
          </div>

          {errorMessage ? (
            <InlineAlert variant="negative">
              <Heading>Scan failed</Heading>
              <Text>{errorMessage}</Text>
            </InlineAlert>
          ) : null}

          {summary ? (
            <InlineAlert variant={summary.unreadable.length > 0 ? 'notice' : 'positive'}>
              <Heading>
                Found {summary.found} game{summary.found === 1 ? '' : 's'}
              </Heading>
              <Content>
                {summary.unreadable.length === 0 ? (
                  <Text>All scanned subdirectories were read cleanly.</Text>
                ) : (
                  <div className="games-unreadable-list">
                    <Text>
                      Skipped {summary.unreadable.length} unreadable path
                      {summary.unreadable.length === 1 ? '' : 's'}:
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
          {summary ? 'Done' : 'Cancel'}
        </Button>
        <Button
          variant="accent"
          isDisabled={!scanner || !rootPath.trim() || scanMutation.isPending}
          onPress={() => handleSubmit()}
        >
          <FolderSearchIcon />
          <Text>{scanMutation.isPending ? 'Scanning…' : 'Start Scan'}</Text>
        </Button>
      </ButtonGroup>
    </Dialog>
  );
}
