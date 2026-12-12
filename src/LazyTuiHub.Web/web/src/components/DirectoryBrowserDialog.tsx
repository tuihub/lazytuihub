import {
  ActionButton,
  Button,
  ButtonGroup,
  Content,
  Dialog,
  DialogContainer,
  Footer,
  Heading,
  InlineAlert,
  ProgressCircle,
  Text,
  TextField,
} from '@react-spectrum/s2';
import ChevronRight from '@react-spectrum/s2/icons/ChevronRight';
import ChevronUp from '@react-spectrum/s2/icons/ChevronUp';
import Folder from '@react-spectrum/s2/icons/Folder';
import Home from '@react-spectrum/s2/icons/Home';
import Refresh from '@react-spectrum/s2/icons/Refresh';
import { style } from '@react-spectrum/s2/style' with { type: 'macro' };
import { useQuery } from '@tanstack/react-query';
import { type FormEvent, useEffect, useState } from 'react';
import { ApiError, hostFetchJson } from '../services/apiClient';
import { useShellStore } from '../state/shellStore';
import type { FsBrowseResponse } from '../types/api';

const bodyStack = style({
  display: 'flex',
  flexDirection: 'column',
  gap: 12,
  minHeight: '[360px]',
});

const pathForm = style({
  display: 'flex',
  alignItems: 'end',
  gap: 8,
});

const navToolbar = style({
  display: 'flex',
  alignItems: 'center',
  gap: 8,
  flexWrap: 'wrap',
});

const breadcrumbBar = style({
  display: 'flex',
  alignItems: 'center',
  gap: 4,
  flexWrap: 'wrap',
  paddingX: 8,
  paddingY: 4,
  backgroundColor: 'layer-1',
  borderRadius: 'default',
  minHeight: 32,
});

const listBox = style({
  display: 'flex',
  flexDirection: 'column',
  borderWidth: 1,
  borderStyle: 'solid',
  borderColor: 'gray-200',
  borderRadius: 'lg',
  overflowY: 'auto',
  maxHeight: '[300px]',
  minHeight: '[220px]',
  backgroundColor: 'base',
});

const centerBox = style({
  display: 'flex',
  flexDirection: 'column',
  alignItems: 'center',
  justifyContent: 'center',
  gap: 8,
  padding: 32,
  flexGrow: 1,
});

const footerPath = style({
  font: 'code-xs',
  color: 'neutral-subdued',
  overflow: 'hidden',
  textOverflow: 'ellipsis',
  whiteSpace: 'nowrap',
  maxWidth: '[340px]',
});

function splitPathSegments(path: string): { label: string; target: string }[] {
  if (!path) {
    return [];
  }
  const isWindows = /^[A-Za-z]:[\\/]/.test(path);
  const sep = isWindows ? '\\' : '/';
  const normalized = path.replace(/[\\/]+$/, '');
  if (!normalized) {
    return [{ label: '/', target: '/' }];
  }
  if (isWindows) {
    const parts = normalized.split(/[\\/]+/).filter(Boolean);
    const result: { label: string; target: string }[] = [];
    parts.forEach((part, index) => {
      if (index === 0) {
        result.push({ label: `${part}\\`, target: `${part}\\` });
      } else {
        const prefix = result[index - 1].target.replace(/\\$/, '');
        result.push({ label: part, target: `${prefix}${sep}${part}` });
      }
    });
    return result;
  }
  const parts = normalized.split('/').filter(Boolean);
  const result: { label: string; target: string }[] = [{ label: '/', target: '/' }];
  let acc = '';
  for (const part of parts) {
    acc += `/${part}`;
    result.push({ label: part, target: acc });
  }
  return result;
}

function DirectoryBrowserContent({
  initialPath,
  onResolve,
}: {
  initialPath?: string;
  onResolve: (path: string | null) => void;
}) {
  const [browsePath, setBrowsePath] = useState<string>(initialPath?.trim() ?? '');
  const [inputPath, setInputPath] = useState<string>(initialPath?.trim() ?? '');

  const fsQuery = useQuery({
    queryKey: ['host-fs', browsePath],
    queryFn: async () => {
      const qs = browsePath ? `?path=${encodeURIComponent(browsePath)}` : '';
      return hostFetchJson<FsBrowseResponse>(`/api/web/fs${qs}`);
    },
    retry: false,
  });

  useEffect(() => {
    if (fsQuery.data) {
      setInputPath(fsQuery.data.path ?? '');
    }
  }, [fsQuery.data]);

  const navigateTo = (nextPath: string) => {
    setBrowsePath(nextPath);
    setInputPath(nextPath);
  };

  const handlePathSubmit = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    setBrowsePath(inputPath.trim());
  };

  const currentPath = fsQuery.data?.path ?? null;
  const parentPath = fsQuery.data?.parent ?? null;
  const homePath = fsQuery.data?.home ?? null;
  const segments = currentPath ? splitPathSegments(currentPath) : [];

  return (
    <Dialog size="L" data-react-aria-top-layer="true">
      <Heading slot="title">Select Directory</Heading>
      <Content>
        <div className={bodyStack}>
          <form onSubmit={handlePathSubmit} className={pathForm}>
            <TextField
              label="Directory path"
              value={inputPath}
              onChange={setInputPath}
              placeholder="Roots / Drives"
              styles={style({ flexGrow: 1 })}
            />
            <Button type="submit" variant="secondary">
              Go
            </Button>
          </form>

          <div className={navToolbar}>
            <ActionButton isQuiet onPress={() => navigateTo('')} isDisabled={browsePath === ''}>
              <Text>Roots</Text>
            </ActionButton>
            {homePath ? (
              <ActionButton isQuiet onPress={() => navigateTo(homePath)}>
                <Home />
                <Text>Home</Text>
              </ActionButton>
            ) : null}
            <ActionButton
              isQuiet
              isDisabled={!currentPath}
              onPress={() => navigateTo(parentPath ?? '')}
            >
              <ChevronUp />
              <Text>Parent</Text>
            </ActionButton>
            <ActionButton
              isQuiet
              onPress={() => void fsQuery.refetch()}
              aria-label="Refresh folder"
            >
              <Refresh />
            </ActionButton>
          </div>

          {segments.length > 0 ? (
            <nav className={breadcrumbBar} aria-label="Current path breadcrumbs">
              {segments.map((segment, index) => (
                <span key={segment.target} className="lth-breadcrumb-segment">
                  {index > 0 ? <ChevronRight /> : null}
                  <button
                    type="button"
                    className="lth-breadcrumb-btn"
                    onClick={() => navigateTo(segment.target)}
                  >
                    {segment.label}
                  </button>
                </span>
              ))}
            </nav>
          ) : null}

          {fsQuery.isError ? (
            <InlineAlert variant="negative">
              <Heading>Unable to browse directory</Heading>
              <Content>
                {fsQuery.error instanceof ApiError
                  ? fsQuery.error.message
                  : fsQuery.error instanceof Error
                    ? fsQuery.error.message
                    : 'Directory request failed.'}
              </Content>
            </InlineAlert>
          ) : null}

          <div className={listBox} role="listbox" aria-label="Subdirectories">
            {fsQuery.isLoading ? (
              <div className={centerBox}>
                <ProgressCircle aria-label="Loading directories" isIndeterminate />
                <Text>Loading directories...</Text>
              </div>
            ) : fsQuery.data && fsQuery.data.entries.length > 0 ? (
              fsQuery.data.entries.map((entry) => (
                <button
                  key={entry.path}
                  type="button"
                  className="lth-fs-row"
                  onClick={() => navigateTo(entry.path)}
                >
                  <span className="lth-fs-row-icon">
                    <Folder />
                  </span>
                  <span className="lth-fs-row-name">{entry.name}</span>
                  <span className="lth-fs-row-path">{entry.path}</span>
                </button>
              ))
            ) : !fsQuery.isError ? (
              <div className={centerBox}>
                <Text>No subdirectories found in this location.</Text>
              </div>
            ) : null}
          </div>
        </div>
      </Content>
      <Footer>
        <span className={footerPath} title={currentPath ?? 'Choose a folder to select'}>
          {currentPath ?? 'Browse into a folder to select it'}
        </span>
      </Footer>
      <ButtonGroup>
        <Button variant="secondary" onPress={() => onResolve(null)}>
          Cancel
        </Button>
        <Button variant="accent" isDisabled={!currentPath} onPress={() => onResolve(currentPath)}>
          Select Folder
        </Button>
      </ButtonGroup>
    </Dialog>
  );
}

export function DirectoryBrowserDialog() {
  const directoryPrompt = useShellStore((state) => state.directoryPrompt);
  const resolveDirectoryPrompt = useShellStore((state) => state.resolveDirectoryPrompt);

  return (
    <DialogContainer onDismiss={() => resolveDirectoryPrompt(null)}>
      {directoryPrompt ? (
        <DirectoryBrowserContent
          key={directoryPrompt.initialPath ?? '__roots__'}
          initialPath={directoryPrompt.initialPath}
          onResolve={resolveDirectoryPrompt}
        />
      ) : null}
    </DialogContainer>
  );
}
