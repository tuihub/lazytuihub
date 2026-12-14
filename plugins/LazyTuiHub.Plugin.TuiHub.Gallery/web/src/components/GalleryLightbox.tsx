import { ActionButton, Provider, Text } from '@react-spectrum/s2';
import ChevronLeft from '@react-spectrum/s2/icons/ChevronLeft';
import ChevronRight from '@react-spectrum/s2/icons/ChevronRight';
import Close from '@react-spectrum/s2/icons/Close';
import ZoomFitToScreen from '@react-spectrum/s2/icons/ZoomFitToScreen';
import ZoomIn from '@react-spectrum/s2/icons/ZoomIn';
import { useEffect, useState } from 'react';
import { useGalleryI18n } from '../i18n';
import type { GalleryItemDetail } from '../types';

interface GalleryLightboxProps {
  readonly detail: GalleryItemDetail;
  readonly initialPageIndex: number;
  readonly onClose: () => void;
  readonly onNavigateItem?: (delta: -1 | 1) => void;
}

export function GalleryLightbox({
  detail,
  initialPageIndex,
  onClose,
  onNavigateItem,
}: GalleryLightboxProps) {
  const { t } = useGalleryI18n();
  const [pageIndex, setPageIndex] = useState(
    Math.max(0, Math.min(detail.pages.length - 1, initialPageIndex)),
  );
  const [actualSize, setActualSize] = useState(false);

  useEffect(() => {
    setPageIndex(Math.max(0, Math.min(detail.pages.length - 1, initialPageIndex)));
    setActualSize(false);
  }, [detail.pages.length, initialPageIndex]);

  useEffect(() => {
    const handleKey = (event: KeyboardEvent) => {
      if (event.key === 'Escape') {
        event.preventDefault();
        onClose();
      } else if (event.key === 'ArrowLeft') {
        event.preventDefault();
        if (pageIndex > 0) {
          setPageIndex((curr) => curr - 1);
        } else {
          onNavigateItem?.(-1);
        }
      } else if (event.key === 'ArrowRight') {
        event.preventDefault();
        if (pageIndex + 1 < detail.pages.length) {
          setPageIndex((curr) => curr + 1);
        } else {
          onNavigateItem?.(1);
        }
      }
    };
    window.addEventListener('keydown', handleKey);
    return () => window.removeEventListener('keydown', handleKey);
  }, [detail.pages.length, onClose, onNavigateItem, pageIndex]);

  const currentPage = detail.pages[pageIndex] ?? detail.pages[0];
  if (!currentPage) {
    return null;
  }

  return (
    <div className="gal-lightbox" role="dialog" aria-modal="true" aria-label={detail.summary.title}>
      <Provider colorScheme="dark" elementType="div">
        <div className="gal-lightbox-bar">
          <div style={{ display: 'flex', flexDirection: 'column', minWidth: 0 }}>
            <strong style={{ fontSize: 14, overflow: 'hidden', textOverflow: 'ellipsis' }}>
              {detail.summary.title}
            </strong>
            <span style={{ fontSize: 12, opacity: 0.78, fontVariantNumeric: 'tabular-nums' }}>
              {`${pageIndex + 1} / ${detail.pages.length} · ${currentPage.width}×${currentPage.height} · ${currentPage.format.toUpperCase()}`}
              {currentPage.caption ? ` · ${currentPage.caption}` : ''}
            </span>
          </div>
          <div style={{ display: 'flex', alignItems: 'center', gap: 6 }}>
            <ActionButton
              isQuiet
              aria-label={t('gallery.lightbox.prev')}
              onPress={() => {
                if (pageIndex > 0) {
                  setPageIndex((curr) => curr - 1);
                } else {
                  onNavigateItem?.(-1);
                }
              }}
            >
              <ChevronLeft />
            </ActionButton>
            <ActionButton
              isQuiet
              aria-label={t('gallery.lightbox.next')}
              onPress={() => {
                if (pageIndex + 1 < detail.pages.length) {
                  setPageIndex((curr) => curr + 1);
                } else {
                  onNavigateItem?.(1);
                }
              }}
            >
              <ChevronRight />
            </ActionButton>
            <ActionButton isQuiet onPress={() => setActualSize((prev) => !prev)}>
              {actualSize ? <ZoomFitToScreen /> : <ZoomIn />}
              <Text>
                {actualSize ? t('gallery.lightbox.zoomFit') : t('gallery.lightbox.zoomActual')}
              </Text>
            </ActionButton>
            <ActionButton isQuiet aria-label={t('gallery.lightbox.close')} onPress={onClose}>
              <Close />
            </ActionButton>
          </div>
        </div>
      </Provider>

      <div className="gal-lightbox-stage">
        <img
          src={currentPage.originalUri || currentPage.thumbnailUri}
          alt={currentPage.caption || detail.summary.title}
          className="gal-lightbox-img"
          data-zoom={actualSize ? 'actual' : 'fit'}
        />
      </div>

      {detail.pages.length > 1 ? (
        <div className="gal-lightbox-strip">
          {detail.pages.map((page, idx) => (
            <button
              key={page.id}
              type="button"
              className="gal-page-thumb"
              data-active={idx === pageIndex}
              onClick={() => setPageIndex(idx)}
            >
              <img src={page.thumbnailUri} alt="" />
            </button>
          ))}
        </div>
      ) : null}
    </div>
  );
}
